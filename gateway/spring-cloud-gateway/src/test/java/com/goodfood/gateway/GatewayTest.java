package com.goodfood.gateway;

import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webtestclient.autoconfigure.AutoConfigureWebTestClient;
import org.springframework.http.MediaType;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.json.JsonCompareMode;
import org.springframework.test.web.reactive.server.WebTestClient;
import org.springframework.test.web.reactive.server.WebTestClient.ResponseSpec;

/**
 * Base des classes de tests : la gateway entière, sur un port libre, devant de faux services, et de quoi l'appeler.
 * Spring change des réglages quand il se voit dans Kubernetes : les tests lui disent qu'il y est.
 */
@SpringBootTest(
        webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT,
        properties = "spring.main.cloud-platform=kubernetes")
@AutoConfigureWebTestClient
abstract class GatewayTest {

    static final String WEB_ORIGIN = "http://localhost:5173";

    @Autowired
    WebTestClient client;

    /** Donne à la gateway toutes ses variables obligatoires, dont l'adresse de chaque faux service. */
    @DynamicPropertySource
    static void configureGateway(DynamicPropertyRegistry registry) {
        registry.add("PUBLIC_URL", () -> TestTokens.PUBLIC_URL);
        registry.add("WEB_ORIGIN", () -> WEB_ORIGIN);
        for (FakeService service : FakeService.values()) {
            registry.add(service.name() + "_URI", service::address);
        }
    }

    ResponseSpec getWithToken(String path) {
        return client.get().uri(path).headers(headers -> headers.setBearerAuth(TestTokens.valid())).exchange();
    }

    /** Compare le corps entier : la cause de l'erreur n'y est donc jamais. */
    static void assertProblem(ResponseSpec response, int status, String title) {
        response.expectStatus().isEqualTo(status)
                .expectHeader().contentType(MediaType.APPLICATION_PROBLEM_JSON)
                .expectBody().json("{\"status\": %d, \"title\": \"%s\"}".formatted(status, title), JsonCompareMode.STRICT);
    }
}
