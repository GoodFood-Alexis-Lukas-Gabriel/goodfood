package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;

import java.io.IOException;
import java.net.InetAddress;
import java.net.ServerSocket;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;

/** Keycloak accepte la connexion, mais ne donne jamais ses clés. */
@ExtendWith(OutputCaptureExtension.class)
class SilentKeycloakTest extends GatewayTest {

    @DynamicPropertySource
    static void silenceKeycloak(DynamicPropertyRegistry registry) throws IOException {
        // Aucun code ne lit ce port : le système ouvre la connexion lui-même, et rien ne répond.
        ServerSocket silentServer = new ServerSocket(0, 0, InetAddress.getLoopbackAddress());
        registry.add("spring.security.oauth2.resourceserver.jwt.jwk-set-uri",
                () -> "http://127.0.0.1:" + silentServer.getLocalPort());
        registry.add("keycloak.keys-response-timeout", () -> "1s");
    }

    @Test
    void keys_that_never_arrive_answer_503_and_the_cause_is_logged(CapturedOutput output) {
        assertProblem(getWithToken("/orders/1"), 503, "Service indisponible");

        assertThat(output).containsPattern("ERROR.*GET /orders/1 503 .*Could not obtain the keys <- .*ReadTimeoutException");
    }
}
