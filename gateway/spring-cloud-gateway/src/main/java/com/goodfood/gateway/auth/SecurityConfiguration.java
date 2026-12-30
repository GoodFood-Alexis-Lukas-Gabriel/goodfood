package com.goodfood.gateway.auth;

import com.goodfood.gateway.observability.CorrelationIdFilter;
import java.time.Duration;
import java.util.List;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.security.oauth2.server.resource.autoconfigure.reactive.JwkSetUriReactiveJwtDecoderBuilderCustomizer;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.annotation.Order;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpMethod;
import org.springframework.http.client.reactive.ReactorClientHttpConnector;
import org.springframework.security.config.Customizer;
import org.springframework.security.config.web.server.ServerHttpSecurity;
import org.springframework.security.web.server.SecurityWebFilterChain;
import org.springframework.security.web.server.util.matcher.ServerWebExchangeMatchers;
import org.springframework.web.cors.CorsConfiguration;
import org.springframework.web.reactive.function.client.WebClient;
import reactor.core.publisher.Mono;
import reactor.netty.http.client.HttpClient;

/**
 * Qui peut appeler la gateway : une personne avec un jeton de Keycloak, depuis le site web du projet ou hors d'un navigateur.
 * Les pages où elle obtient ce jeton sont ouvertes à tous, et celles du site aussi.
 * Le rôle et le propriétaire se vérifient dans les services ; seules les missions du livreur se vérifient aussi ici.
 */
@Configuration
public class SecurityConfiguration {

    private static final String COURIER = "COURIER";

    /** Tout passe, sans contrôle ni en-tête de sécurité ajouté : Keycloak protège lui-même ses pages. */
    @Bean
    @Order(1) // Avant l'API, qui prend tous les autres chemins.
    SecurityWebFilterChain keycloakPages(
            ServerHttpSecurity http, @Value("${keycloak.public-paths}") String[] publicPaths) {
        return http
                .securityMatcher(ServerWebExchangeMatchers.pathMatchers(publicPaths))
                .authorizeExchange(exchanges -> exchanges.anyExchange().permitAll())
                // Le navigateur envoie le formulaire de connexion avec « Origin: null » : le CORS de l'API le refuserait.
                .cors(ServerHttpSecurity.CorsSpec::disable)
                .csrf(ServerHttpSecurity.CsrfSpec::disable)
                .headers(ServerHttpSecurity.HeaderSpec::disable)
                .build();
    }

    @Bean
    @Order(2)
    SecurityWebFilterChain api(
            ServerHttpSecurity http,
            @Value("${WEB_ORIGIN}") String webOrigin,
            @Value("${customer-web.public-paths}") String[] webSitePaths) {
        CorsConfiguration cors = corsFor(webOrigin);
        return http
                .authorizeExchange(exchanges -> exchanges
                        .pathMatchers("/livez", "/readyz", "/actuator/health/**", "/actuator/prometheus").permitAll()
                        // Stripe n'a pas de jeton : Payment vérifie la signature de chaque webhook.
                        .pathMatchers(HttpMethod.POST, "/payments/webhooks/stripe").permitAll()
                        // Les missions du livreur. Delivery revérifie le rôle, puis que la mission est la sienne.
                        .pathMatchers(HttpMethod.GET, "/delivery/deliveries/available", "/delivery/deliveries/mine")
                        .hasRole(COURIER)
                        .pathMatchers(HttpMethod.POST, "/delivery/deliveries/**").hasRole(COURIER)
                        // Le site ne contient aucune donnée : c'est lui qui envoie la personne se connecter.
                        .pathMatchers(HttpMethod.GET, webSitePaths).permitAll()
                        .anyExchange().authenticated())
                .oauth2ResourceServer(resourceServer -> resourceServer
                        .jwt(Customizer.withDefaults())
                        // Un refus repart comme une erreur : ProblemDetailsErrorHandler écrit la réponse.
                        .authenticationEntryPoint((exchange, refusal) -> Mono.error(refusal))
                        .accessDeniedHandler((exchange, refusal) -> Mono.error(refusal)))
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
