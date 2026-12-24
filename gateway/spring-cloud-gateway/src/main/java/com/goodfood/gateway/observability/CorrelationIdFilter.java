package com.goodfood.gateway.observability;

import java.util.UUID;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.core.Ordered;
import org.springframework.core.annotation.Order;
import org.springframework.stereotype.Component;
import org.springframework.web.server.ServerWebExchange;
import org.springframework.web.server.WebFilter;
import org.springframework.web.server.WebFilterChain;
import reactor.core.publisher.Mono;

/**
 * Donne à chaque requête un identifiant qui la suit de service en service, et écrit une ligne de journal par réponse.
 * Passe avant la sécurité : un refus porte aussi son identifiant.
 */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE)
public class CorrelationIdFilter implements WebFilter {

    public static final String HEADER = "X-Correlation-Id";
    public static final String LOG_FIELD = "correlationId";

    private static final int MAX_LENGTH = 100;

    private static final Logger log = LoggerFactory.getLogger(CorrelationIdFilter.class);

    @Override
    public Mono<Void> filter(ServerWebExchange exchange, WebFilterChain chain) {
        String received = exchange.getRequest().getHeaders().getFirst(HEADER);
        String correlationId = isUsable(received) ? received : UUID.randomUUID().toString();

        exchange.getResponse().getHeaders().set(HEADER, correlationId);
        exchange.getResponse().beforeCommit(() -> Mono.fromRunnable(() -> logResponse(exchange, correlationId)));

        return chain.filter(exchange.mutate().request(request -> request.header(HEADER, correlationId)).build());
    }

    /** Mêmes règles qu'Order Service : il remplacerait un identifiant refusé, et les deux journaux ne se suivraient plus. */
    private static boolean isUsable(String correlationId) {
        return correlationId != null
                && !correlationId.isBlank()
                && correlationId.length() <= MAX_LENGTH
                && correlationId.chars().noneMatch(Character::isISOControl);
    }

    /** Le chemin sans ses paramètres : ils peuvent porter un code de connexion ou un jeton. */
    private static void logResponse(ServerWebExchange exchange, String correlationId) {
        log.atInfo()
                .addKeyValue(LOG_FIELD, correlationId)
                .log("{} {} {}",
                        exchange.getRequest().getMethod(),
                        exchange.getRequest().getPath(),
                        exchange.getResponse().getStatusCode());
    }
}
