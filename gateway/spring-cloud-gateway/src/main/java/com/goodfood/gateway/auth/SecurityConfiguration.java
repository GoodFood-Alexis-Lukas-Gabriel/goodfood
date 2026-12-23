package com.goodfood.gateway.auth;

import com.goodfood.gateway.observability.CorrelationIdFilter;
import java.time.Duration;
import java.util.List;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.security.oauth2.server.resource.autoconfigure.reactive.JwkSetUriReactiveJwtDecoderBuilderCustomizer;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.http.HttpHeaders;
import org.springframework.http.client.reactive.ReactorClientHttpConnector;
import org.springframework.security.config.Customizer;
import org.springframework.security.config.web.server.ServerHttpSecurity;
import org.springframework.security.web.server.SecurityWebFilterChain;
import org.springframework.web.cors.CorsConfiguration;
import org.springframework.web.reactive.function.client.WebClient;
import reactor.core.publisher.Mono;
import reactor.netty.http.client.HttpClient;

/** Qui peut appeler la gateway : une personne avec un jeton de Keycloak, depuis le site web du projet ou hors d'un navigateur. */
@Configuration
public class SecurityConfiguration {

    @Bean
    SecurityWebFilterChain api(ServerHttpSecurity http, @Value("${WEB_ORIGIN}") String webOrigin) {
        CorsConfiguration cors = corsFor(webOrigin);
        return http
                .authorizeExchange(exchanges -> exchanges
                        .pathMatchers("/livez", "/readyz", "/actuator/health/**", "/actuator/prometheus").permitAll()
                        .anyExchange().authenticated())
                .oauth2ResourceServer(resourceServer -> resourceServer
                        .jwt(Customizer.withDefaults())
                        // Un refus repart comme une erreur : ProblemDetailsErrorHandler écrit la réponse.
                        .authenticationEntryPoint((exchange, refusal) -> Mono.error(refusal)))
                // Réglé ici plutôt que par un bean CorsConfigurationSource, que Spring donne d'office à chaque chaîne.
                .cors(spec -> spec.configurationSource(exchange -> cors))
                // Le jeton est dans un en-tête, pas dans un cookie : un autre site ne peut pas le faire envoyer.
                // Gardée, cette protection répondrait 403 au lieu de 401 à un POST sans jeton.
                .csrf(ServerHttpSecurity.CsrfSpec::disable)
                // Aucune session à fermer ici. Gardée, la page de déconnexion répondrait sans jeton à POST /logout.
                .logout(ServerHttpSecurity.LogoutSpec::disable)
                .build();
    }

    /**
     * Lit les clés de Keycloak avec le client HTTP des routes, donc le même délai de connexion, et un délai de réponse.
     * Le client que Spring Security prendrait à la place attend sans fin un Keycloak muet, et la personne avec lui.
     */
    @Bean
    JwkSetUriReactiveJwtDecoderBuilderCustomizer keysClient(
            HttpClient routesClient, @Value("${keycloak.keys-response-timeout}") Duration responseTimeout) {
        ReactorClientHttpConnector connector = new ReactorClientHttpConnector(routesClient.responseTimeout(responseTimeout));
        return tokenDecoder -> tokenDecoder.webClient(WebClient.builder().clientConnector(connector).build());
    }

    private static CorsConfiguration corsFor(String webOrigin) {
        CorsConfiguration cors = new CorsConfiguration();
        cors.setAllowedOrigins(List.of(webOrigin));
        cors.setAllowedMethods(List.of("GET", "POST", "PUT", "PATCH", "DELETE"));
        cors.setAllowedHeaders(List.of(
                HttpHeaders.AUTHORIZATION, HttpHeaders.CONTENT_TYPE, CorrelationIdFilter.HEADER, "Idempotency-Key"));
        cors.setExposedHeaders(List.of(CorrelationIdFilter.HEADER, HttpHeaders.LOCATION));
        return cors;
    }
}
