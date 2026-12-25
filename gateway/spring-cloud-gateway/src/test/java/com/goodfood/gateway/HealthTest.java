package com.goodfood.gateway;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.test.web.server.LocalManagementPort;
import org.springframework.test.web.reactive.server.WebTestClient.ResponseSpec;

/** Ce que la gateway dit de sa santé, sans jeton, et sur quel port. */
class HealthTest extends GatewayTest {

    @LocalManagementPort
    private int managementPort;

    @Test
    void health_is_up_on_the_management_port_only() {
        assertUp(client.get().uri("http://localhost:" + managementPort + "/actuator/health").exchange());

        assertProblem(client.get().uri("/actuator/health").exchange(), 404, "Route inconnue");
    }

    @ParameterizedTest
    @ValueSource(strings = {"/livez", "/readyz"})
    void probes_answer_on_the_api_port(String probe) {
        assertUp(client.get().uri(probe).exchange());
    }

    private static void assertUp(ResponseSpec response) {
        response.expectStatus().isOk().expectBody().jsonPath("$.status").isEqualTo("UP");
    }
}
