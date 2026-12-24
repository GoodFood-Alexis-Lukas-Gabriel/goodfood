package com.goodfood.gateway;

import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_ALLOW_CREDENTIALS;
import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_ALLOW_HEADERS;
import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_ALLOW_METHODS;
import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_ALLOW_ORIGIN;
import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_EXPOSE_HEADERS;
import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_REQUEST_HEADERS;
import static org.springframework.http.HttpHeaders.ACCESS_CONTROL_REQUEST_METHOD;
import static org.springframework.http.HttpHeaders.AUTHORIZATION;
import static org.springframework.http.HttpHeaders.ORIGIN;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;

/** Quel site web peut appeler la gateway depuis un navigateur. */
class CorsTest extends GatewayTest {

    /** Le navigateur demande d'abord la permission (OPTIONS, sans jeton), puis envoie la vraie requête. */
    @Test
    void the_web_origin_is_allowed() {
        String headersOfAnOrder = "authorization, content-type, idempotency-key, x-correlation-id";
        client.options().uri("/orders")
                .header(ORIGIN, WEB_ORIGIN)
                .header(ACCESS_CONTROL_REQUEST_METHOD, "POST")
                .header(ACCESS_CONTROL_REQUEST_HEADERS, headersOfAnOrder)
                .exchange()
                .expectStatus().isOk()
                .expectHeader().valueEquals(ACCESS_CONTROL_ALLOW_ORIGIN, WEB_ORIGIN)
                .expectHeader().valueEquals(ACCESS_CONTROL_ALLOW_METHODS, "GET,POST,PUT,PATCH,DELETE")
                .expectHeader().valueEquals(ACCESS_CONTROL_ALLOW_HEADERS, headersOfAnOrder)
                // Le jeton voyage dans un en-tête : le navigateur n'a pas à envoyer de cookies.
                .expectHeader().doesNotExist(ACCESS_CONTROL_ALLOW_CREDENTIALS);

        client.post().uri("/orders")
                .header(ORIGIN, WEB_ORIGIN)
                .headers(headers -> headers.setBearerAuth(TestTokens.valid()))
                .exchange()
                .expectStatus().isOk()
                .expectHeader().valueEquals(ACCESS_CONTROL_ALLOW_ORIGIN, WEB_ORIGIN)
                .expectHeader().valueEquals(ACCESS_CONTROL_EXPOSE_HEADERS, "X-Correlation-Id, Location");
    }

    @Test
    void an_unknown_origin_is_refused() {
        client.options().uri("/orders")
                .header(ORIGIN, "http://unknown.example")
                .header(ACCESS_CONTROL_REQUEST_METHOD, "POST")
                .exchange()
                .expectStatus().isForbidden()
                .expectHeader().doesNotExist(ACCESS_CONTROL_ALLOW_ORIGIN);
    }

    /**
     * Sans cet en-tête, le navigateur cache la réponse au site web, qui ne sait pas qu'il doit reconnecter la personne.
     * Deux cas, car Spring Security refuse par deux chemins : pas de jeton, puis un jeton illisible.
     */
    @ParameterizedTest
    @ValueSource(strings = {"", "Bearer unreadable"})
    void a_401_keeps_its_cors_headers(String authorization) {
        client.get().uri("/orders/1")
                .header(ORIGIN, WEB_ORIGIN)
                .header(AUTHORIZATION, authorization)
                .exchange()
                .expectStatus().isUnauthorized()
                .expectHeader().valueEquals(ACCESS_CONTROL_ALLOW_ORIGIN, WEB_ORIGIN);
    }
}
