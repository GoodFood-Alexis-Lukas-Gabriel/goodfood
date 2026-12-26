package com.goodfood.gateway.errors;

import static org.springframework.http.HttpStatus.FORBIDDEN;
import static org.springframework.http.HttpStatus.GATEWAY_TIMEOUT;
import static org.springframework.http.HttpStatus.INTERNAL_SERVER_ERROR;
import static org.springframework.http.HttpStatus.NOT_FOUND;
import static org.springframework.http.HttpStatus.SERVICE_UNAVAILABLE;
import static org.springframework.http.HttpStatus.UNAUTHORIZED;

import com.goodfood.gateway.observability.CorrelationIdFilter;
import java.io.IOException;
import java.util.Objects;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.autoconfigure.web.WebProperties;
import org.springframework.boot.webflux.autoconfigure.error.AbstractErrorWebExceptionHandler;
import org.springframework.boot.webflux.error.ErrorAttributes;
import org.springframework.context.ApplicationContext;
import org.springframework.core.annotation.Order;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatusCode;
import org.springframework.http.MediaType;
import org.springframework.http.ProblemDetail;
import org.springframework.http.codec.ServerCodecConfigurer;
import org.springframework.http.server.reactive.ServerHttpRequest;
import org.springframework.security.access.AccessDeniedException;
import org.springframework.security.authentication.AuthenticationCredentialsNotFoundException;
import org.springframework.security.oauth2.core.OAuth2AuthenticationException;
import org.springframework.stereotype.Component;
import org.springframework.web.reactive.function.client.WebClientException;
import org.springframework.web.reactive.function.client.WebClientRequestException;
import org.springframework.web.reactive.function.server.RequestPredicates;
import org.springframework.web.reactive.function.server.RouterFunction;
import org.springframework.web.reactive.function.server.RouterFunctions;
import org.springframework.web.reactive.function.server.ServerRequest;
import org.springframework.web.reactive.function.server.ServerResponse;
import org.springframework.web.server.ResponseStatusException;
import org.springframework.web.server.ServerWebExchange;
import org.springframework.web.util.DisconnectedClientHelper;
import reactor.core.publisher.Mono;

/**
 * Répond aux erreurs de la gateway en application/problem+json, comme les services .NET.
 * La cause va au journal, jamais dans la réponse.
 * Quelques refus, écrits par Spring ou par son serveur HTTP, ne passent pas ici : le README les liste, sans corps.
 */
@Component
@Order(-1) // Avant le traitement par défaut de Spring (0), qui répondrait sans corps.
public class ProblemDetailsErrorHandler extends AbstractErrorWebExceptionHandler {

    private static final Logger log = LoggerFactory.getLogger(ProblemDetailsErrorHandler.class);

    public ProblemDetailsErrorHandler(
            ErrorAttributes errorAttributes, WebProperties web, ApplicationContext context, ServerCodecConfigurer codecs) {
        super(errorAttributes, web.getResources(), context);
        setMessageWriters(codecs.getWriters());
    }

    /**
     * Spring Boot croit que toute connexion coupée est celle du client, et rend alors un 500 vide.
     * Tant que la réponse n'est pas partie, c'est un service qui a coupé : l'erreur prend le type que Spring
     * réserve aux appels vers un autre serveur, et suit le chemin normal.
     */
    @Override
    public Mono<Void> handle(ServerWebExchange exchange, Throwable error) {
        boolean droppedByAService = !exchange.getResponse().isCommitted()
                && DisconnectedClientHelper.isClientDisconnectedException(error);
        return super.handle(exchange, droppedByAService ? failedCall(exchange.getRequest(), error) : error);
    }

    private static WebClientRequestException failedCall(ServerHttpRequest request, Throwable error) {
        return new WebClientRequestException(error, request.getMethod(), request.getURI(), HttpHeaders.EMPTY);
    }

    @Override
    protected RouterFunction<ServerResponse> getRoutingFunction(ErrorAttributes errorAttributes) {
        return RouterFunctions.route(RequestPredicates.all(), this::respond);
    }

    private Mono<ServerResponse> respond(ServerRequest request) {
        Throwable error = getError(request);
        ProblemDetail problem = problemOf(error);
        ServerResponse.BodyBuilder response = ServerResponse.status(problem.getStatus())
                .contentType(MediaType.APPLICATION_PROBLEM_JSON);
        if (problem.getStatus() == UNAUTHORIZED.value()) {
            boolean tokenRefused = error instanceof OAuth2AuthenticationException;
            response.header(HttpHeaders.WWW_AUTHENTICATE, tokenRefused ? "Bearer error=\"invalid_token\"" : "Bearer");
        }
        return response.bodyValue(problem);
    }

    private static ProblemDetail problemOf(Throwable error) {
        if (isServiceUnreachable(error)) {
            return problem(SERVICE_UNAVAILABLE, "Service indisponible");
        }
        return switch (error) {
            case AuthenticationCredentialsNotFoundException e -> problem(UNAUTHORIZED, "Authentification requise");
            case OAuth2AuthenticationException e -> problem(UNAUTHORIZED, "Jeton refusé");
            case AccessDeniedException e -> problem(FORBIDDEN, "Accès refusé");
            case ResponseStatusException e when e.getStatusCode() == NOT_FOUND -> problem(NOT_FOUND, "Route inconnue");
            // Une faute de l'appelant : comptée comme une panne, elle laisserait n'importe qui remplir le journal.
            case ResponseStatusException e when e.getStatusCode().is4xxClientError() -> problem(e.getStatusCode(), "Requête refusée");
            case ResponseStatusException e when e.getStatusCode() == GATEWAY_TIMEOUT -> problem(GATEWAY_TIMEOUT, "Délai dépassé");
            default -> problem(INTERNAL_SERVER_ERROR, "Erreur interne");
        };
    }

    /** Vrai aussi quand les clés de Keycloak sont injoignables : la gateway ne peut pas vérifier le jeton. */
    private static boolean isServiceUnreachable(Throwable error) {
        return causesOf(error).anyMatch(cause -> cause instanceof IOException || cause instanceof WebClientException);
    }

    /** L'erreur elle-même, puis ce qui l'a provoquée, jusqu'à la cause d'origine. */
    private static Stream<Throwable> causesOf(Throwable error) {
        return Stream.iterate(error, Objects::nonNull, Throwable::getCause);
    }

    private static ProblemDetail problem(HttpStatusCode status, String title) {
        ProblemDetail problem = ProblemDetail.forStatus(status);
        problem.setTitle(title);
        return problem;
    }

    /** Remplace celle de Spring Boot, qui écrit l'adresse avec ses paramètres (codes de connexion, jetons). */
    @Override
    protected void logError(ServerRequest request, ServerResponse response, Throwable error) {
        HttpStatusCode status = response.statusCode();
        if (!status.is5xxServerError()) {
            return;
        }
        boolean unexpected = status == INTERNAL_SERVER_ERROR;
        // Toute la chaîne : c'est la cause d'origine, au bout, qui distingue un Keycloak arrêté d'un realm absent.
        String causes = causesOf(error).map(Throwable::toString).collect(Collectors.joining(" <- "));
        log.atError()
                .addKeyValue(CorrelationIdFilter.LOG_FIELD, correlationIdOf(request))
                .setCause(unexpected ? error : null)
                .log("{} {} {} : {}", request.method(), request.path(), status, causes);
    }

    /** Lu dans la réponse : la requête vue ici est celle d'avant CorrelationIdFilter. */
    private static String correlationIdOf(ServerRequest request) {
        return request.exchange().getResponse().getHeaders().getFirst(CorrelationIdFilter.HEADER);
    }
}
