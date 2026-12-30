package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;
import static org.junit.jupiter.params.provider.Arguments.argumentSet;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;
import java.util.regex.Pattern;
import java.util.stream.Stream;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.Arguments;
import org.junit.jupiter.params.provider.CsvSource;
import org.junit.jupiter.params.provider.FieldSource;
import org.junit.jupiter.params.provider.MethodSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpMethod;
import org.springframework.test.web.reactive.server.WebTestClient.ResponseSpec;

/** Qui passe la gateway, et qui est refusé. */
@ExtendWith(OutputCaptureExtension.class)
class AccessTest extends GatewayTest {

    private static final Path WEB_SITE_PAGES = Path.of("../../apps/customer-web/src/App.tsx");
    private static final Pattern PAGE_ADDRESS = Pattern.compile(" path=\"([^\"]+)\"");

    static final List<Arguments> REFUSED_TOKENS = List.of(
            argumentSet("expired", TestTokens.expired()),
            argumentSet("signed by another key", TestTokens.signedByAnotherKey()),
            argumentSet("from another issuer", TestTokens.fromAnotherIssuer()),
            argumentSet("for another service", TestTokens.forAnotherService()),
            argumentSet("for no named service", TestTokens.withoutAudience()),
            argumentSet("unreadable", "unreadable"));

    @ParameterizedTest
    @ValueSource(strings = {
        "/catalog/restaurants",
        "/orders/1",
        "/customers/1/orders",
        "/payments/1",
        "/delivery/deliveries/mine",
        "/delivery/deliveries/by-order/1/stream",
        "/saga/1",
        "/unknown",
        "/logout", // Spring Security y répond lui-même quand sa page de déconnexion n'est pas coupée.
    })
    void without_token_a_route_answers_401(String path) {
        for (HttpMethod method : List.of(HttpMethod.GET, HttpMethod.POST)) {
            ResponseSpec response = client.method(method).uri(path).exchange();

            assertProblem(response, 401, "Authentification requise");
            response.expectHeader().valueEquals(HttpHeaders.WWW_AUTHENTICATE, "Bearer");
        }
    }

    @ParameterizedTest
    @FieldSource("REFUSED_TOKENS")
    void a_refused_token_answers_401(String token) {
        ResponseSpec response = getOrderWith(token);

        assertProblem(response, 401, "Jeton refusé");
        response.expectHeader().valueEquals(HttpHeaders.WWW_AUTHENTICATE, "Bearer error=\"invalid_token\"");
    }

    @ParameterizedTest
    @CsvSource({
        "GET,  /delivery/deliveries/available",
        "GET,  /delivery/deliveries/mine",
        "POST, /delivery/deliveries/1/accept",
        "POST, /delivery/deliveries/1/pickup",
        "POST, /delivery/deliveries/1/complete",
        "POST, /delivery/deliveries/1/positions",
    })
    void only_a_courier_reaches_delivery_missions(HttpMethod method, String path) {
        callAs("COURIER", method, path).expectStatus().isOk();

        assertProblem(callAs("CUSTOMER", method, path), 403, "Accès refusé");
        assertProblem(callAs("ADMIN", method, path), 403, "Accès refusé");
    }

    @ParameterizedTest
    @ValueSource(strings = {
        "/delivery/deliveries/by-order/1",
        "/delivery/deliveries/by-order/1/stream",
        "/delivery/deliveries/1/route",
    })
    void a_customer_can_follow_a_delivery(String path) {
        callAs("CUSTOMER", HttpMethod.GET, path).expectStatus().isOk();
    }

    /** Stripe n'a pas de jeton. Payment vérifie la signature : elle doit lui arriver. */
    @Test
    void stripe_webhooks_pass_without_token() {
        client.post().uri("/payments/webhooks/stripe").header("Stripe-Signature", "t=1,v1=signature").exchange()
                .expectStatus().isOk();

        assertThat(FakeService.PAYMENT.lastPath()).isEqualTo("/webhooks/stripe");
        assertThat(FakeService.PAYMENT.lastHeader("Stripe-Signature")).isEqualTo("t=1,v1=signature");
    }

    @ParameterizedTest
    @CsvSource({
        "GET,  /payments/webhooks/stripe",
        "POST, /payments/webhooks/stripe/1",
        "POST, /payments/webhooks/other",
    })
    void nothing_else_of_payment_passes_without_token(HttpMethod method, String path) {
        assertProblem(client.method(method).uri(path).exchange(), 401, "Authentification requise");
    }

    /** Qui recharge une page, ou colle son adresse, la demande à la gateway avant d'être connecté. */
    @ParameterizedTest
    @MethodSource("pagesOfTheWebSite")
    void each_page_of_the_web_site_opens_without_token(String page) {
        client.get().uri(page).exchange().expectStatus().isOk();

        assertThat(FakeService.CUSTOMER_WEB.lastPath()).isEqualTo(page);
    }

    /** Lues dans le code du site : une page ajoutée là-bas et oubliée dans customer-web.public-paths est ainsi vue. */
    static Stream<String> pagesOfTheWebSite() throws IOException {
        // La seule adresse que le site écrit par une constante, rangée dans un autre fichier.
        String code = Files.readString(WEB_SITE_PAGES).replace("path={CALLBACK_PATH}", "path=\"/connexion/retour\"");
        assertThat(code).as("une autre page écrite par une constante, à traduire ici aussi").doesNotContain("path={");
        List<String> pagesInTheCode = PAGE_ADDRESS.matcher(code).results()
                .map(address -> address.group(1))
                // Sa page « introuvable », pour toute autre adresse : la gateway, elle, refuse ce qu'elle ne connaît pas.
                .filter(address -> !address.equals("*"))
                .map(address -> address.replaceAll(":\\w+", "1"))
                .toList();
        assertThat(pagesInTheCode).as("pages trouvées dans %s", WEB_SITE_PAGES).isNotEmpty();
        // L'accueil n'a pas d'adresse dans ce fichier.
        return Stream.concat(Stream.of("/"), pagesInTheCode.stream());
    }

    @ParameterizedTest
    @CsvSource({
        "POST, /panier",
        "GET,  /panier/1",
        "GET,  /commandesx",
    })
    void nothing_else_of_the_web_site_passes_without_token(HttpMethod method, String path) {
        assertProblem(client.method(method).uri(path).exchange(), 401, "Authentification requise");
    }

    /** Le service le revérifie : il lui faut le jeton entier. */
    @Test
    void a_valid_token_is_forwarded() {
        String token = TestTokens.valid();

        getOrderWith(token).expectStatus().isOk();

        assertThat(FakeService.ORDER.lastHeader(HttpHeaders.AUTHORIZATION)).isEqualTo("Bearer " + token);
    }

    @Test
    void logs_never_contain_the_token(CapturedOutput output) {
        String accepted = TestTokens.valid();
        String refused = TestTokens.expired();

        getOrderWith(accepted).expectStatus().isOk();
        getOrderWith(refused).expectStatus().isUnauthorized();

        assertThat(output)
                .contains("GET /orders/1 200", "GET /orders/1 401")
                .doesNotContain(accepted, refused);
    }

    @Test
    void api_answers_carry_security_headers() {
        getOrderWith(TestTokens.valid())
                .expectHeader().valueEquals("X-Content-Type-Options", "nosniff")
                .expectHeader().valueEquals("X-Frame-Options", "DENY")
                .expectHeader().valueEquals(HttpHeaders.CACHE_CONTROL, "no-cache, no-store, max-age=0, must-revalidate");
    }

    /** Keycloak choisit lui-même ceux de ses pages : la gateway n'en ajoute aucun. */
    @Test
    void keycloak_pages_get_no_security_header_from_the_gateway() {
        client.get().uri("/realms/goodfood/account").exchange()
                .expectStatus().isOk()
                .expectHeader().doesNotExist("X-Content-Type-Options")
                .expectHeader().doesNotExist("X-Frame-Options")
                .expectHeader().doesNotExist(HttpHeaders.CACHE_CONTROL);
    }

    private ResponseSpec callAs(String role, HttpMethod method, String path) {
        return client.method(method).uri(path)
                .headers(headers -> headers.setBearerAuth(TestTokens.withRole(role))).exchange();
    }

    private ResponseSpec getOrderWith(String token) {
        return client.get().uri("/orders/1").headers(headers -> headers.setBearerAuth(token)).exchange();
    }
}
