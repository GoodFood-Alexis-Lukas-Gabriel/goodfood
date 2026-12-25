package com.goodfood.gateway;

import com.sun.net.httpserver.HttpServer;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;

/** Keycloak donne ses clés, puis s'arrête. */
class StoppedKeycloakTest extends GatewayTest {

    private static final HttpServer KEYCLOAK = FakeService.KEYCLOAK.startServer();

    @DynamicPropertySource
    static void readTheKeysFromTheServerThatStops(DynamicPropertyRegistry registry) {
        registry.add("spring.security.oauth2.resourceserver.jwt.jwk-set-uri",
                () -> FakeService.addressOf(KEYCLOAK) + FakeService.KEYS_PATH);
    }

    /** La gateway garde les clés déjà lues : une personne connectée ne remarque pas la panne. */
    @Test
    void known_keys_still_work_when_keycloak_is_down() {
        getWithToken("/orders/1").expectStatus().isOk();

        KEYCLOAK.stop(0);

        getWithToken("/orders/1").expectStatus().isOk();
    }
}
