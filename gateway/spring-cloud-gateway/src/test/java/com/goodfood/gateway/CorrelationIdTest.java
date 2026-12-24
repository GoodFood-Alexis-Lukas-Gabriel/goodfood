package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.FieldSource;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.http.HttpHeaders;

/** L'identifiant qui suit une requête : dans la réponse, chez le service et dans le journal. */
@ExtendWith(OutputCaptureExtension.class)
class CorrelationIdTest extends GatewayTest {

    private static final String HEADER = "X-Correlation-Id";

    private static final String LONGEST_ALLOWED = "a".repeat(100);
    private static final String TOO_LONG = "a".repeat(101);
    private static final String WITH_A_CONTROL_CHARACTER = "abc\t123";

    static final List<String> USABLE = List.of("abc-123", LONGEST_ALLOWED);
    static final List<String> UNUSABLE = List.of("", TOO_LONG, WITH_A_CONTROL_CHARACTER);

    @Test
    void a_missing_id_is_created() {
        String created = answeredId(new HttpHeaders());

        assertThat(UUID.fromString(created)).isNotNull();
        assertThat(FakeService.ORDER.lastHeader(HEADER)).isEqualTo(created);
    }

    @ParameterizedTest
    @FieldSource("USABLE")
    void a_received_id_is_forwarded_and_logged(String received, CapturedOutput output) {
        String answered = answeredId(headersWith(received));

        assertThat(answered).isEqualTo(received);
        assertThat(FakeService.ORDER.lastHeader(HEADER)).isEqualTo(received);
        assertThat(output).contains("\"message\":\"GET /orders/1 200 OK\",\"correlationId\":\"%s\"".formatted(received));
    }

    @ParameterizedTest
    @FieldSource("UNUSABLE")
    void an_unusable_id_is_replaced(String received) {
        String replacement = answeredId(headersWith(received));

        assertThat(UUID.fromString(replacement)).isNotNull();
        assertThat(FakeService.ORDER.lastHeader(HEADER)).isEqualTo(replacement);
    }

    @Test
    void a_refused_request_gets_an_id_too() {
        client.get().uri("/orders/1").exchange()
                .expectStatus().isUnauthorized()
                .expectHeader().exists(HEADER);
    }

    private static HttpHeaders headersWith(String correlationId) {
        HttpHeaders headers = new HttpHeaders();
        headers.set(HEADER, correlationId);
        return headers;
    }

    private String answeredId(HttpHeaders requestHeaders) {
        requestHeaders.setBearerAuth(TestTokens.valid());
        return client.get().uri("/orders/1")
                .headers(headers -> headers.addAll(requestHeaders))
                .exchange()
                .returnResult(String.class).getResponseHeaders().getFirst(HEADER);
    }
}
