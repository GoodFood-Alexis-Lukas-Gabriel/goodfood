package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.awaitility.Awaitility.await;

import com.sun.net.httpserver.HttpExchange;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.concurrent.BlockingQueue;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.http.MediaType;
import org.springframework.test.context.TestPropertySource;
import reactor.core.publisher.Flux;
import reactor.test.StepVerifier;

/** Le suivi d'une livraison en temps réel passe la gateway sans être retenu ni coupé. */
// Plus court que les 10 s de la gateway, pour que le silence à tester le soit aussi.
@TestPropertySource(properties = "spring.cloud.gateway.server.webflux.httpclient.response-timeout=1s")
class TrackingStreamTest extends GatewayTest {

    private static final Duration LONGER_THAN_THE_RESPONSE_TIMEOUT = Duration.ofSeconds(2);
    private static final Duration TEST_TIMEOUT = Duration.ofSeconds(10);

    private static final BlockingQueue<HttpExchange> RECEIVED_BY_DELIVERY = new LinkedBlockingQueue<>();
    private static volatile boolean deliveryIsStuck;

    /** Le flux ouvert, vu du faux Delivery : le test y écrit, et le ferme. */
    private HttpExchange stream;

    static {
        FakeService.DELIVERY.answerOn("/deliveries/by-order/live/stream", request -> {
            if (!deliveryIsStuck) {
                request.getResponseHeaders().set("Content-Type", MediaType.TEXT_EVENT_STREAM_VALUE);
                request.sendResponseHeaders(200, 0); // 0 : sans longueur annoncée, la réponse reste ouverte.
                send(request, "current state");
            }
            RECEIVED_BY_DELIVERY.add(request);
        });
    }

    /** Un flux oublié ferait attendre l'arrêt de la gateway. */
    @AfterEach
    void closeStreams() {
        if (stream != null) {
            stream.close();
        }
        RECEIVED_BY_DELIVERY.forEach(HttpExchange::close);
        RECEIVED_BY_DELIVERY.clear();
        deliveryIsStuck = false;
    }

    @Test
    void each_event_passes_as_soon_as_it_is_sent() throws InterruptedException {
        StepVerifier.create(openStream())
                .expectNext("current state")
                .then(() -> send(stream, "position 1"))
                .expectNext("position 1")
                .then(() -> send(stream, "position 2"))
                .expectNext("position 2")
                .thenCancel()
                .verify(TEST_TIMEOUT);
    }

    @Test
    void a_silence_longer_than_the_response_timeout_does_not_cut_the_stream() throws InterruptedException {
        StepVerifier.create(openStream())
                .expectNext("current state")
                .expectNoEvent(LONGER_THAN_THE_RESPONSE_TIMEOUT)
                .then(() -> send(stream, "position"))
                .expectNext("position")
                .thenCancel()
                .verify(TEST_TIMEOUT);
    }

    @Test
    void a_stream_that_opens_too_late_answers_504_and_can_be_opened_again() throws InterruptedException {
        deliveryIsStuck = true;
        assertProblem(getWithToken("/delivery/deliveries/by-order/live/stream"), 504, "Délai dépassé");

        nextRequestReceivedByDelivery().close();
        deliveryIsStuck = false;

        StepVerifier.create(openStream()).expectNext("current state").thenCancel().verify(TEST_TIMEOUT);
    }

    /** Delivery ferme le flux quand la commande est livrée, ou quand le jeton expire. */
    @Test
    void the_stream_ends_when_the_service_ends_it() throws InterruptedException {
        StepVerifier.create(openStream())
                .expectNext("current state")
                .then(() -> stream.close())
                .expectComplete()
                .verify(TEST_TIMEOUT);
    }

    @Test
    void a_client_that_leaves_closes_the_stream_of_the_service() throws InterruptedException {
        StepVerifier.create(openStream()).expectNext("current state").thenCancel().verify(TEST_TIMEOUT);

        // Une première écriture peut encore réussir, le temps que la fermeture arrive.
        await().atMost(TEST_TIMEOUT).untilAsserted(() ->
                assertThatThrownBy(() -> send(stream, "position")).isInstanceOf(UncheckedIOException.class));
    }

    private Flux<String> openStream() throws InterruptedException {
        Flux<String> events = getWithToken("/delivery/deliveries/by-order/live/stream")
                .expectStatus().isOk()
                .returnResult(String.class).getResponseBody();
        stream = nextRequestReceivedByDelivery();
        return events;
    }

    private static HttpExchange nextRequestReceivedByDelivery() throws InterruptedException {
        return RECEIVED_BY_DELIVERY.poll(TEST_TIMEOUT.toSeconds(), TimeUnit.SECONDS);
    }

    private static void send(HttpExchange stream, String event) {
        try {
            stream.getResponseBody().write("data: %s\n\n".formatted(event).getBytes(StandardCharsets.UTF_8));
            stream.getResponseBody().flush();
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
}
