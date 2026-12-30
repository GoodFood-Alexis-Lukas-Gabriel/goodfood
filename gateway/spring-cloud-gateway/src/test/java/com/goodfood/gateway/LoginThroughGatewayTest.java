package com.goodfood.gateway;

import static org.assertj.core.api.Assertions.assertThat;

import com.nimbusds.jose.JOSEException;
import com.nimbusds.jose.crypto.RSASSAVerifier;
import com.nimbusds.jose.jwk.RSAKey;
import com.nimbusds.jwt.JWTClaimsSet;
import com.nimbusds.jwt.SignedJWT;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.file.Path;
import java.text.ParseException;
import java.time.Duration;
import java.util.Base64;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import java.util.stream.Collectors;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.CsvSource;
import org.junit.jupiter.params.provider.EnumSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.env.YamlPropertySourceLoader;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.core.env.PropertySource;
import org.springframework.core.io.FileSystemResource;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.util.TestSocketUtils;
import org.springframework.web.util.HtmlUtils;
import org.springframework.web.util.UriComponentsBuilder;
import org.testcontainers.containers.GenericContainer;
import org.testcontainers.containers.wait.strategy.Wait;
import org.testcontainers.junit.jupiter.Container;
import org.testcontainers.junit.jupiter.Testcontainers;
import org.testcontainers.utility.MountableFile;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * Une personne se connecte sur les pages d'un vrai Keycloak, à travers la gateway. Seul test qui demande Docker.
 * Keycloak est lancé comme par son chart : même version, même commande, même realm.
 */
@Testcontainers
@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.DEFINED_PORT, properties = "management.server.port=0")
class LoginThroughGatewayTest {

    private static final Path KEYCLOAK_CHART = Path.of("../../infra/helm/charts/keycloak");
    private static final int KEYCLOAK_PORT = 8080;

    // Choisi avant de démarrer Keycloak, qui écrit l'adresse publique dans ses pages et dans chaque jeton.
    private static final int GATEWAY_PORT = TestSocketUtils.findAvailableTcpPort();
    private static final String PUBLIC_URL = "http://localhost:" + GATEWAY_PORT;
    private static final String REALM_URL = PUBLIC_URL + "/realms/goodfood";

    // Tirés au hasard à chaque lancement, et gardés en mémoire seulement.
    private static final String PASSWORD = UUID.randomUUID().toString();
    private static final RSAKey SIGNING_KEY = TestTokens.newSigningKey();

    // Preuve à usage unique (PKCE) : l'appli donne l'empreinte en ouvrant la page, puis la valeur en échangeant son code.
    // Les deux viennent de l'exemple de la RFC 7636, annexe B.
    private static final String PROOF = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    private static final String PROOF_FINGERPRINT = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

    // Le premier formulaire de la page est celui de la connexion.
    private static final Pattern FORM_ADDRESS = Pattern.compile(" action=\"([^\"]+)\"");

    @Container
    private static final GenericContainer<?> KEYCLOAK = new GenericContainer<>(imageOfTheChart())
            .withCommand("start-dev", "--import-realm")
            // Copié et non monté : Docker peut tourner sur une autre machine, qui n'a pas ce fichier.
            .withCopyFileToContainer(
                    MountableFile.forHostPath(KEYCLOAK_CHART.resolve("realm-export.json")),
                    "/opt/keycloak/data/import/realm-export.json")
            .withEnv(Map.of(
                    "KC_HOSTNAME", PUBLIC_URL,
                    "KC_HOSTNAME_BACKCHANNEL_DYNAMIC", "true",
                    "KC_HTTP_ENABLED", "true",
                    "WEB_ORIGIN", GatewayTest.WEB_ORIGIN,
                    "DEMO_USERS_PASSWORD", PASSWORD,
                    "REALM_RSA_KEY", privateKeyOnOneLine()))
            .withExposedPorts(KEYCLOAK_PORT)
            .waitingFor(Wait.forHttp("/realms/goodfood").withStartupTimeout(Duration.ofMinutes(3)));

    private final HttpClient browser = HttpClient.newHttpClient();

    @DynamicPropertySource
    static void putTheGatewayInFrontOfKeycloak(DynamicPropertyRegistry registry) {
        GatewayTest.configureGateway(registry);
        registry.add("server.port", () -> GATEWAY_PORT);
        registry.add("PUBLIC_URL", () -> PUBLIC_URL);
        registry.add("KEYCLOAK_URI",
                () -> "http://%s:%d".formatted(KEYCLOAK.getHost(), KEYCLOAK.getMappedPort(KEYCLOAK_PORT)));
    }

    /** L'identifiant est fixe dans le realm : sans cela, une commande perdrait son propriétaire quand Keycloak est recréé. */
    @ParameterizedTest
    @CsvSource({
        "demo-client,  CUSTOMER, 11111111-1111-4111-8111-111111111111",
        "demo-livreur, COURIER,  22222222-2222-4222-8222-222222222222",
        "demo-admin,   ADMIN,    33333333-3333-4333-8333-333333333333",
    })
    void each_demo_user_logs_in_and_gets_its_role(String username, String role, String id) throws Exception {
        SignedJWT token = exchangeCode(App.WEB, logIn(App.WEB, username));

        assertThat(token.verify(new RSASSAVerifier(SIGNING_KEY))).isTrue();
        JWTClaimsSet claims = token.getJWTClaimsSet();
        assertThat(claims.getIssuer()).isEqualTo(REALM_URL);
        assertThat(claims.getSubject()).isEqualTo(id);
        assertThat(claims.getJSONObjectClaim("realm_access")).isEqualTo(Map.of("roles", List.of(role)));
        assertThat(claims.getAudience()).containsExactlyInAnyOrder(
                "catalog-service", "order-service", "payment-service", "delivery-service", "saga-orchestrator",
                "spring-cloud-gateway");
        assertThat(statusOfAnOrderWith(token)).isEqualTo(200);
    }

    @Test
    void the_mobile_client_returns_to_the_app() throws Exception {
        URI returnAddress = logIn(App.MOBILE, "demo-livreur");

        assertThat(returnAddress).hasScheme("goodfood");
        assertThat(statusOfAnOrderWith(exchangeCode(App.MOBILE, returnAddress))).isEqualTo(200);
    }

    /** Lancé sur un poste ou servi par la gateway : le realm connaît l'adresse de retour et l'origine des deux. */
    @ParameterizedTest
    @EnumSource(names = {"WEB", "WEB_BEHIND_GATEWAY"})
    void the_web_site_logs_in_and_out_from_its_own_address(App site) throws Exception {
        URI returnAddress = logIn(site, "demo-client");
        assertThat(returnAddress.toString()).startsWith(site.returnAddress + "?");

        JsonNode tokens = tokensFor(site, returnAddress);
        assertThat(statusOfAnOrderWith(accessTokenIn(tokens))).isEqualTo(200);

        HttpResponse<String> logout = open(logoutTowards(site.origin, tokens).toUriString());
        assertThat(logout.statusCode()).isEqualTo(302);
        assertThat(returnAddressIn(logout)).isEqualTo(URI.create(site.origin));
    }

    /** L'adresse publique est aussi celle de l'API et de Keycloak : une seule de ses pages reçoit le code de connexion. */
    @ParameterizedTest
    @ValueSource(strings = {"/", "/autre", "/connexion/retour/autre"})
    void no_other_page_of_the_gateway_receives_a_login(String path) throws Exception {
        HttpResponse<String> response = open(loginPageOf(App.WEB_BEHIND_GATEWAY)
                .replaceQueryParam("redirect_uri", PUBLIC_URL + path)
                .toUriString());

        assertThat(response.statusCode()).isEqualTo(400);
    }

    @Test
    void a_logout_does_not_return_to_an_unknown_page() throws Exception {
        JsonNode tokens = tokensFor(App.WEB_BEHIND_GATEWAY, logIn(App.WEB_BEHIND_GATEWAY, "demo-client"));

        assertThat(open(logoutTowards(PUBLIC_URL + "/autre", tokens).toUriString()).statusCode()).isEqualTo(400);
    }

    @ParameterizedTest
    @EnumSource
    void a_login_without_pkce_is_refused(App app) throws Exception {
        HttpResponse<String> response = open(loginPageOf(app).toUriString());

        assertThat(response.statusCode()).isEqualTo(302);
        assertThat(returnAddressIn(response)).hasParameter("error", "invalid_request");
    }

    /** Le site web lit ces adresses dans Keycloak avant d'ouvrir la page : celles du cluster ne le mèneraient nulle part. */
    @ParameterizedTest
    @ValueSource(strings = {"authorization_endpoint", "token_endpoint", "end_session_endpoint"})
    void keycloak_only_gives_public_addresses(String address) throws Exception {
        JsonNode addresses = JsonMapper.shared().readTree(open(REALM_URL + "/.well-known/openid-configuration").body());

        assertThat(addresses.path(address).asString()).startsWith(REALM_URL + "/");
    }

    /** Remplit la page de connexion comme un navigateur. Rend l'adresse où Keycloak renvoie la personne. */
    private URI logIn(App app, String username) throws IOException, InterruptedException {
        HttpResponse<String> page = open(loginPageOf(app)
                .queryParam("code_challenge", PROOF_FINGERPRINT)
                .queryParam("code_challenge_method", "S256")
                .toUriString());
        assertThat(page.statusCode()).isEqualTo(200);
        Matcher formAddress = FORM_ADDRESS.matcher(page.body());
        assertThat(formAddress.find()).as("formulaire de connexion dans la page").isTrue();

        HttpResponse<String> response = submit(
                HttpRequest.newBuilder(URI.create(HtmlUtils.htmlUnescape(formAddress.group(1))))
                        .header("Origin", "null")
                        .header("Cookie", cookiesSetBy(page)),
                Map.of("username", username, "password", PASSWORD));
        assertThat(response.statusCode()).isEqualTo(302);
        return returnAddressIn(response);
    }

    private SignedJWT exchangeCode(App app, URI returnAddress) throws Exception {
        return accessTokenIn(tokensFor(app, returnAddress));
    }

    /** Échange contre des jetons le code que Keycloak a mis dans l'adresse de retour. */
    private JsonNode tokensFor(App app, URI returnAddress) throws IOException, InterruptedException {
        String code = UriComponentsBuilder.fromUri(returnAddress).build().getQueryParams().getFirst("code");
        HttpRequest.Builder request = HttpRequest.newBuilder(URI.create(REALM_URL + "/protocol/openid-connect/token"));
        if (app.origin != null) {
            // Un navigateur l'ajoute lui-même. Keycloak refuse l'échange à une origine qu'il ne connaît pas.
            request.header("Origin", app.origin);
        }
        HttpResponse<String> response = submit(request,
                Map.of("grant_type", "authorization_code", "client_id", app.clientId, "redirect_uri", app.returnAddress,
                        "code", code, "code_verifier", PROOF));
        assertThat(response.statusCode()).isEqualTo(200);
        return JsonMapper.shared().readTree(response.body());
    }

    private static SignedJWT accessTokenIn(JsonNode tokens) throws ParseException {
        return SignedJWT.parse(tokens.path("access_token").asString());
    }

    /** L'adresse que le site ouvre pour déconnecter la personne, avec celle où il veut qu'elle revienne. */
    private static UriComponentsBuilder logoutTowards(String returnAddress, JsonNode tokens) {
        return UriComponentsBuilder.fromUriString(REALM_URL + "/protocol/openid-connect/logout")
                .queryParam("id_token_hint", tokens.path("id_token").asString())
                .queryParam("post_logout_redirect_uri", returnAddress);
    }

    private int statusOfAnOrderWith(SignedJWT token) throws IOException, InterruptedException {
        HttpRequest request = HttpRequest.newBuilder(URI.create(PUBLIC_URL + "/orders/1"))
                .header("Authorization", "Bearer " + token.serialize())
                .build();
        return browser.send(request, HttpResponse.BodyHandlers.ofString()).statusCode();
    }

    private HttpResponse<String> open(String address) throws IOException, InterruptedException {
        return browser.send(HttpRequest.newBuilder(URI.create(address)).build(), HttpResponse.BodyHandlers.ofString());
    }

    private HttpResponse<String> submit(HttpRequest.Builder request, Map<String, String> fields)
            throws IOException, InterruptedException {
        UriComponentsBuilder form = UriComponentsBuilder.newInstance();
        fields.forEach((name, value) -> form.queryParam(name, "{" + name + "}"));
        String body = form.encode().buildAndExpand(fields).getQuery();
        return browser.send(
                request.header("Content-Type", "application/x-www-form-urlencoded")
                        .POST(HttpRequest.BodyPublishers.ofString(body))
                        .build(),
                HttpResponse.BodyHandlers.ofString());
    }

    private static UriComponentsBuilder loginPageOf(App app) {
        return UriComponentsBuilder.fromUriString(REALM_URL + "/protocol/openid-connect/auth")
                .queryParam("client_id", app.clientId)
                .queryParam("redirect_uri", app.returnAddress)
                .queryParam("response_type", "code")
                .queryParam("scope", "openid");
    }

    /** Renvoyés à la main : Keycloak les réserve à HTTPS. Un navigateur fait une exception pour localhost, Java non. */
    private static String cookiesSetBy(HttpResponse<String> page) {
        return page.headers().allValues("Set-Cookie").stream()
                .map(cookie -> cookie.substring(0, cookie.indexOf(';')))
                .collect(Collectors.joining("; "));
    }

    private static URI returnAddressIn(HttpResponse<String> response) {
        return URI.create(response.headers().firstValue("Location").orElseThrow());
    }

    private static String imageOfTheChart() {
        try {
            PropertySource<?> values = new YamlPropertySourceLoader()
                    .load("chart de Keycloak", new FileSystemResource(KEYCLOAK_CHART.resolve("values.yaml"))).getFirst();
            return values.getProperty("image.repository") + ":" + values.getProperty("image.tag");
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }

    /** Le format que le realm attend. */
    private static String privateKeyOnOneLine() {
        try {
            return Base64.getEncoder().encodeToString(SIGNING_KEY.toPrivateKey().getEncoded());
        } catch (JOSEException e) {
            throw new IllegalStateException(e);
        }
    }

    /** Les deux applis que Keycloak connaît, et l'adresse où il ramène la personne. Le site web en a deux. */
    private enum App {
        WEB("goodfood-web", GatewayTest.WEB_ORIGIN, "/"),
        WEB_BEHIND_GATEWAY("goodfood-web", PUBLIC_URL, "/connexion/retour"),
        MOBILE("goodfood-mobile", "goodfood://callback");

        private final String clientId;
        private final String origin;
        private final String returnAddress;

        App(String clientId, String origin, String returnPath) {
            this.clientId = clientId;
            this.origin = origin;
            this.returnAddress = origin + returnPath;
        }

        /** Hors d'un navigateur, une appli n'a pas d'origine. */
        App(String clientId, String returnAddress) {
            this.clientId = clientId;
            this.origin = null;
            this.returnAddress = returnAddress;
        }
    }
}
