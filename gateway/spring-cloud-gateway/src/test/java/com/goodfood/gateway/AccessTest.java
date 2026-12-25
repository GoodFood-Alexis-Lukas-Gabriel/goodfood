package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;
import static org.junit.jupiter.params.provider.Arguments.argumentSet;

import java.util.List;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.Arguments;
import org.junit.jupiter.params.provider.FieldSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpMethod;
import org.springframework.test.web.reactive.server.WebTestClient.ResponseSpec;

/** Qui passe la gateway, et qui est refusé. */
@ExtendWith(OutputCaptureExtension.class)
class AccessTest extends GatewayTest {

    static final List<Arguments> REFUSED_TOKENS = List.of(
            argumentSet("expired", TestTokens.expired()),
            argumentSet("signed by another key", TestTokens.signedByAnotherKey()),
            argumentSet("from another issuer", TestTokens.fromAnotherIssuer()),
            argumentSet("for another service", TestTokens.forAnotherService()),
            argumentSet("for no named service", TestTokens.withoutAudience()),
            argumentSet("unreadable", "unreadable"));

    @ParameterizedTest
    @ValueSource(strings = {
        "/catalog/restaurants",
        "/orders/1",
        "/customers/1/orders",
        "/payments/1",
        "/delivery/deliveries/mine",
        "/saga/1",
        "/unknown",
        "/logout", // Spring Security y répond lui-même quand sa page de déconnexion n'est pas coupée.
    })
    void without_token_every_route_answers_401(String path) {
        for (HttpMethod method : List.of(HttpMethod.GET, HttpMethod.POST)) {
            ResponseSpec response = client.method(method).uri(path).exchange();

            assertProblem(response, 401, "Authentification requise");
            response.expectHeader().valueEquals(HttpHeaders.WWW_AUTHENTICATE, "Bearer");
        }
    }

    @ParameterizedTest
    @FieldSource("REFUSED_TOKENS")
    void a_refused_token_answers_401(String token) {
        ResponseSpec response = getOrderWith(token);

        assertProblem(response, 401, "Jeton refusé");
        response.expectHeader().valueEquals(HttpHeaders.WWW_AUTHENTICATE, "Bearer error=\"invalid_token\"");
    }

    /** Le service le revérifie : il lui faut le jeton entier. */
    @Test
    void a_valid_token_is_forwarded() {
        String token = TestTokens.valid();

        getOrderWith(token).expectStatus().isOk();

        assertThat(FakeService.ORDER.lastHeader(HttpHeaders.AUTHORIZATION)).isEqualTo("Bearer " + token);
    }

    @Test
    void logs_never_contain_the_token(CapturedOutput output) {
        String accepted = TestTokens.valid();
        String refused = TestTokens.expired();

        getOrderWith(accepted).expectStatus().isOk();
        getOrderWith(refused).expectStatus().isUnauthorized();

        assertThat(output)
                .contains("GET /orders/1 200", "GET /orders/1 401")
                .doesNotContain(accepted, refused);
    }

    @Test
    void api_answers_carry_security_headers() {
        getOrderWith(TestTokens.valid())
                .expectHeader().valueEquals("X-Content-Type-Options", "nosniff")
                .expectHeader().valueEquals("X-Frame-Options", "DENY")
                .expectHeader().valueEquals(HttpHeaders.CACHE_CONTROL, "no-cache, no-store, max-age=0, must-revalidate");
    }

    /** Keycloak choisit lui-même ceux de ses pages : la gateway n'en ajoute aucun. */
    @Test
    void keycloak_pages_get_no_security_header_from_the_gateway() {
        client.get().uri("/realms/goodfood/account").exchange()
                .expectStatus().isOk()
                .expectHeader().doesNotExist("X-Content-Type-Options")
                .expectHeader().doesNotExist("X-Frame-Options")
                .expectHeader().doesNotExist(HttpHeaders.CACHE_CONTROL);
    }

    private ResponseSpec getOrderWith(String token) {
        return client.get().uri("/orders/1").headers(headers -> headers.setBearerAuth(token)).exchange();
    }
}
