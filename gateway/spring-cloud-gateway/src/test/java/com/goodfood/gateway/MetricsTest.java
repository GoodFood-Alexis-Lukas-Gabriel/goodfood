package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;
import static org.awaitility.Awaitility.await;

import org.junit.jupiter.api.Test;
import org.springframework.boot.test.context.TestConfiguration;
import org.springframework.boot.test.web.server.LocalManagementPort;
import org.springframework.cloud.gateway.route.RouteLocator;
import org.springframework.cloud.gateway.route.builder.RouteLocatorBuilder;
import org.springframework.context.annotation.Bean;

/** Ce que Prometheus lit : la durée et l'issue des requêtes de chaque route, sur le port interne seulement. */
class MetricsTest extends GatewayTest {

    private static final String METRICS_PATH = "/actuator/prometheus";

    @LocalManagementPort
    private int managementPort;

    /** Prometheus calcule « 95 % des réponses en moins de… » à partir de ces tranches de durée. */
    @Test
    void requests_are_counted_by_route_and_by_duration() {
        getWithToken("/catalog/restaurants").expectStatus().isOk();

        awaitMetric("spring_cloud_gateway_requests_seconds_bucket\\{.*routeId=\"catalog\".*,le=\"1\\.0\"} 1\n");
    }

    @Test
    void a_stopped_service_counts_as_a_server_error_of_its_route() {
        getWithToken("/stopped-service").expectStatus().isEqualTo(503);

        awaitMetric("spring_cloud_gateway_requests_seconds_count\\{.*outcome=\"SERVER_ERROR\",routeId=\"stopped-service\".*} 1\n");
    }

    @Test
    void metrics_are_not_public() {
        assertProblem(client.get().uri(METRICS_PATH).exchange(), 404, "Route inconnue");
    }

    /** La gateway peut compter une requête juste après y avoir répondu. */
    private void awaitMetric(String pattern) {
        await().untilAsserted(() -> assertThat(publishedMetrics()).containsPattern(pattern));
    }

    private String publishedMetrics() {
        return client.get().uri("http://localhost:" + managementPort + METRICS_PATH).exchange()
                .expectStatus().isOk()
                .expectBody(String.class).returnResult().getResponseBody();
    }

    @TestConfiguration
    static class StoppedService {

        @Bean
        RouteLocator stoppedService(RouteLocatorBuilder routes) {
            return routes.routes()
                    .route("stopped-service", route -> route.path("/stopped-service").uri("http://127.0.0.1:1"))
                    .build();
        }
    }
}
