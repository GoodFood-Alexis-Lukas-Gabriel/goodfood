package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;

import java.io.IOException;
import java.io.UncheckedIOException;
import java.net.InetAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.concurrent.Semaphore;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.CsvSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.test.context.TestConfiguration;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.cloud.gateway.route.RouteLocator;
import org.springframework.cloud.gateway.route.builder.RouteLocatorBuilder;
import org.springframework.context.annotation.Bean;
import org.springframework.http.HttpHeaders;
import org.springframework.http.MediaType;
import org.springframework.test.context.TestPropertySource;
import reactor.core.publisher.Flux;
import reactor.netty.http.client.PrematureCloseException;
import reactor.test.StepVerifier;

/** Où va chaque chemin public, et ce que reçoit la personne quand sa requête n'aboutit pas. */
// Plus court que les 10 s de la gateway, mais plus long que ses 2 s pour se connecter.
@TestPropertySource(properties = "spring.cloud.gateway.server.webflux.httpclient.response-timeout=3s")
@ExtendWith(OutputCaptureExtension.class)
class RoutingTest extends GatewayTest {

    @ParameterizedTest
    @CsvSource({
        "/catalog/restaurants,      CATALOG,      /restaurants",
        "/orders/1,                 ORDER,        /orders/1",
        "/customers/1/orders,       ORDER,        /customers/1/orders",
        "/payments/webhooks/stripe, PAYMENT,      /webhooks/stripe",
        "/delivery/deliveries/1,    DELIVERY,     /deliveries/1",
        "/saga/1,                   SAGA,         /1",
        "/realms/goodfood/account,  KEYCLOAK,     /realms/goodfood/account",
        "/resources/login/img.png,  KEYCLOAK,     /resources/login/img.png",
        "/restaurants/1,            CUSTOMER_WEB, /restaurants/1",
        "/commandes/1,              CUSTOMER_WEB, /commandes/1",
        "/assets/index.js,          CUSTOMER_WEB, /assets/index.js",
        "/favicon.svg,              CUSTOMER_WEB, /favicon.svg",
    })
    void each_public_path_reaches_its_service(String publicPath, FakeService service, String receivedPath) {
        getWithToken(publicPath).expectStatus().isOk();

        assertThat(service.lastPath()).isEqualTo(receivedPath);
    }

    /** Le site répond 200, avec sa page, à une adresse inconnue : une appli la prendrait pour la réponse de l'API. */
    @ParameterizedTest
    @ValueSource(strings = {
        "/catalog/restaurants", "/orders/1", "/customers/1/orders", "/payments/1", "/delivery/deliveries/1", "/saga/1",
    })
    void the_web_site_never_receives_an_api_request(String path) {
        getWithToken("/panier").expectStatus().isOk();

        getWithToken(path).expectStatus().isOk();

        assertThat(FakeService.CUSTOMER_WEB.lastPath()).isEqualTo("/panier");
    }

    /** Sinon la gateway ajoute « no-store », et le navigateur télécharge de nouveau tout le site à chaque visite. */
    @Test
    void the_web_site_chooses_how_long_a_browser_keeps_its_files() {
        String oneYear = "public, max-age=31536000, immutable";
        FakeService.CUSTOMER_WEB.answerOn("/assets/kept.js", request -> {
            request.getResponseHeaders().set(HttpHeaders.CACHE_CONTROL, oneYear);
            request.sendResponseHeaders(200, -1); // -1 : pas de corps.
            request.close();
        });

        client.get().uri("/assets/kept.js").exchange()
                .expectStatus().isOk()
                .expectHeader().valueEquals(HttpHeaders.CACHE_CONTROL, oneYear);
    }

    /** De Keycloak, seules les pages de connexion sont publiques : qui a sa console peut se donner tous les rôles. */
    @ParameterizedTest
    @ValueSource(strings = {
        "/admin/master/console/",
        "/admin/realms/goodfood/users",
        "/realms/master/protocol/openid-connect/auth",
    })
    void admin_console_and_master_realm_are_not_published(String path) {
        assertProblem(getWithToken(path), 404, "Route inconnue");
    }

    @ParameterizedTest
    @ValueSource(strings = {"/closed-port", "/unknown-name"})
    void an_unreachable_service_answers_503(String path) {
        assertProblem(getWithToken(path), 503, "Service indisponible");
    }

    @Test
    void a_service_that_drops_the_connection_answers_503() {
        assertProblem(getWithToken("/dropped-connection"), 503, "Service indisponible");
    }

    @Test
    void a_slow_service_answers_504() {
        assertProblem(getWithToken("/no-answer"), 504, "Délai dépassé");
    }

    /** Le client a déjà reçu un 200 : la gateway ne peut plus répondre 503, elle coupe à son tour. */
    @Test
    void a_service_that_cuts_a_stream_cuts_it_for_the_client() {
        Flux<String> events = getWithToken("/cut-stream")
                .expectStatus().isOk()
                .returnResult(String.class).getResponseBody();

        StepVerifier.create(events)
                .expectNext("position")
                .then(BrokenServices.EVENT_READ::release)
                .expectError(PrematureCloseException.class)
                .verify(Duration.ofSeconds(10));
    }

    @Test
    void an_unknown_path_answers_404() {
        assertProblem(getWithToken("/unknown"), 404, "Route inconnue");
    }

    /** Une faute de l'appelant n'est pas une panne : aucune ligne d'erreur au journal. */
    @Test
    void a_wrong_method_or_format_keeps_its_status(CapturedOutput output) {
        assertProblem(client.post().uri("/livez").exchange(), 405, "Requête refusée");
        assertProblem(client.get().uri("/livez").accept(MediaType.IMAGE_PNG).exchange(), 406, "Requête refusée");

        assertThat(output).contains("POST /livez 405").doesNotContainPattern("ERROR.*/livez");
    }

    /** C'est par cet identifiant qu'on retrouve la cause : la réponse ne la donne pas. */
    @Test
    void the_cause_of_an_error_is_logged_with_the_answered_id(CapturedOutput output) {
        String answeredId = getWithToken("/closed-port")
                .returnResult(String.class).getResponseHeaders().getFirst("X-Correlation-Id");

        assertThat(output).containsPattern("ERROR.*GET /closed-port 503 .*Connect\\w*Exception.*" + answeredId);
    }

    @Test
    void an_unexpected_error_is_logged_without_its_parameters(CapturedOutput output) {
        assertProblem(getWithToken("/too-long-header?session_code=abc123"), 500, "Erreur interne");

        assertThat(output)
                .contains("GET /too-long-header 500 INTERNAL_SERVER_ERROR : io.netty.handler.codec.http.TooLongHttpHeaderException")
                .doesNotContain("abc123");
    }

    /** Des routes de plus, chacune vers un service en panne à sa façon. */
    @TestConfiguration
    static class BrokenServices {

        /** Coupé avant que le client ait lu l'événement, le flux peut arriver en erreur sans lui. */
        static final Semaphore EVENT_READ = new Semaphore(0);

        @Bean
        RouteLocator brokenServices(RouteLocatorBuilder routes) {
            return routes.routes()
                    .route(route -> route.path("/closed-port").uri("http://127.0.0.1:1"))
                    .route(route -> route.path("/unknown-name").uri("http://unknown-service.invalid"))
                    .route(route -> route.path("/dropped-connection").uri(serviceThat(BrokenServices::dropsTheConnection)))
                    .route(route -> route.path("/no-answer").uri(serviceThat(BrokenServices::neverAnswers)))
                    .route(route -> route.path("/cut-stream").uri(serviceThat(BrokenServices::cutsTheStream)))
                    .route(route -> route.path("/too-long-header").uri(serviceThat(BrokenServices::sendsATooLongHeader)))
                    .build();
        }

        /** Avec ce réglage, la fermeture qui suit envoie un « connection reset » au lieu d'une fin normale. */
        private static void dropsTheConnection(Socket connection) throws IOException {
            connection.setSoLinger(true, 0);
        }

        private static void neverAnswers(Socket connection) throws IOException {
            waitUntilTheGatewayLeaves(connection);
        }

        /** Envoie un événement, attend qu'il soit lu, puis ferme sans le dernier morceau qui annonce la fin. */
        private static void cutsTheStream(Socket connection) throws IOException {
            String response = "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n"
                    + "10\r\ndata: position\n\n\r\n"; // 10 : la longueur de l'événement, en hexadécimal.
            connection.getOutputStream().write(response.getBytes(StandardCharsets.US_ASCII));
            EVENT_READ.acquireUninterruptibly();
            connection.shutdownOutput();
            waitUntilTheGatewayLeaves(connection);
        }

        private static void sendsATooLongHeader(Socket connection) throws IOException {
            String response = "HTTP/1.1 200 OK\r\nX-Too-Long: " + "a".repeat(20_000) + "\r\n\r\n";
            connection.getOutputStream().write(response.getBytes(StandardCharsets.US_ASCII));
            waitUntilTheGatewayLeaves(connection);
        }

        private static void waitUntilTheGatewayLeaves(Socket connection) throws IOException {
            connection.getInputStream().readAllBytes();
        }

        /** Démarre un service qui traite mal la première requête reçue, puis s'arrête. Rend son adresse. */
        private static String serviceThat(Misbehaviour misbehaves) {
            try {
                ServerSocket server = new ServerSocket(0, 0, InetAddress.getLoopbackAddress());
                Thread.ofVirtual().start(() -> {
                    try (server; Socket connection = server.accept()) {
                        connection.getInputStream().read();
                        misbehaves.on(connection);
                    } catch (IOException e) {
                        throw new UncheckedIOException(e);
                    }
                });
                return "http://127.0.0.1:" + server.getLocalPort();
            } catch (IOException e) {
                throw new UncheckedIOException(e);
            }
        }

        private interface Misbehaviour {
            void on(Socket connection) throws IOException;
        }
    }
}
