package com.goodfood.gateway;

import java.util.List;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpMethod;
import org.springframework.test.web.reactive.server.WebTestClient.ResponseSpec;

/** Qui passe la gateway, et qui est refusé. */
class AccessTest extends GatewayTest {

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
}
