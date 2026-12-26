package com.goodfood.notification.email.mailjet;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.assertj.core.api.Assertions.catchThrowable;
import static org.junit.jupiter.params.provider.Arguments.argumentSet;

import com.goodfood.notification.events.MessageRejectedException;
import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import com.sun.net.httpserver.HttpServer;
import java.io.IOException;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.Base64;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.concurrent.locks.LockSupport;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.Timeout;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.Arguments;
import org.junit.jupiter.params.provider.FieldSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.slf4j.LoggerFactory;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.core.io.ClassPathResource;
import tools.jackson.databind.json.JsonMapper;

/** Ce que le service demande à Mailjet, et ce qu'il comprend de ses réponses. Un faux serveur répond, sur ce poste. */
@ExtendWith(OutputCaptureExtension.class)
class MailjetEmailSenderTest {

    private static final String KEY = "cle-de-test";
    private static final String SECRET = "secret-de-test";
    private static final String SENDER = "envoi@goodfood.example";
    private static final String DEMO_RECIPIENT = "demo@goodfood.example";

    private static final String ACCEPTED = "{\"Messages\": [{\"Status\": \"success\"}]}";
    private static final String UNREADABLE = "Réponse de Mailjet illisible : l'e-mail est peut-être parti";

    static final List<Arguments> REFUSALS = List.of(
            argumentSet("cet e-mail refusé (400)", 400,
                    """
                    {"Messages": [{"Status": "error", "Errors": [{"ErrorCode": "mj-0013", "StatusCode": 400}]}]}""",
                    "Mailjet a refusé l'e-mail : mj-0013"),
            argumentSet("demande refusée (400)", 400, "{\"ErrorCode\": \"mj-0002\"}", "Mailjet a refusé l'e-mail : HTTP 400"),
            argumentSet("clé refusée (401)", 401, "", "Mailjet a refusé l'e-mail : HTTP 401"),
            argumentSet("expéditeur refusé (403)", 403, "{\"ErrorCode\": \"send-0008\"}",
                    "Mailjet a refusé l'e-mail : HTTP 403"),
            argumentSet("réponse sans résultat", 200, "{}", UNREADABLE),
            argumentSet("résultat d'une autre forme", 200, "{\"Messages\": 1}", UNREADABLE),
            argumentSet("statut inconnu", 200, "{\"Messages\": [{\"Status\": \"perhaps\"}]}", UNREADABLE));

    static final List<Arguments> OUTAGES = List.of(
            argumentSet("Mailjet saturé (429)", answer(429, ""), "MailjetRateLimitException"),
            argumentSet("Mailjet en panne (500)", answer(500, ""), "MailjetServerException"),
            argumentSet("réponse sans fin, coupée après 10 s", (HttpHandler) MailjetEmailSenderTest::answerWithoutEnd,
                    "MailjetClientCommunicationException"));

    private final List<ReceivedRequest> receivedRequests = new CopyOnWriteArrayList<>();

    private HttpServer fakeMailjet;

    @BeforeEach
    void startFakeMailjet() throws IOException {
        fakeMailjet = HttpServer.create(new InetSocketAddress(InetAddress.getLoopbackAddress(), 0), 0);
        fakeMailjet.start();
    }

    @AfterEach
    void stopFakeMailjet() {
        fakeMailjet.stop(0);
    }

    @Test
    void accepted_email_is_sent_once_with_its_event_id() throws IOException {
        mailjetWill(answer(200, ACCEPTED));
        UUID eventId = UUID.randomUUID();

        sender().send(eventId, "Commande reçue", "<p>Merci</p>");

        assertThat(receivedRequests).hasSize(1);
        ReceivedRequest request = receivedRequests.getFirst();
        assertThat(request.authorization()).isEqualTo("Basic " + base64((KEY + ":" + SECRET).getBytes(StandardCharsets.UTF_8)));
        String expectedEmail = """
                {
                  "From": {"Email": "%s", "Name": "GoodFood"},
                  "To": [{"Email": "%s"}],
                  "Cc": [],
                  "Bcc": [],
                  "Subject": "Commande reçue",
                  "HTMLPart": "<p>Merci</p>",
                  "InlinedAttachments": [
                    {"Filename": "logo.png", "ContentType": "image/png", "ContentID": "logo", "Base64Content": "%s"}],
                  "CustomID": "%s",
                  "CustomCampaign": "%s",
                  "DeduplicateCampaign": true
                }""".formatted(SENDER, DEMO_RECIPIENT, base64(logo()), eventId, eventId);
        JsonMapper json = JsonMapper.shared();
        // Le SDK ajoute des champs vides, que ce service n'utilise pas.
        assertThat(json.readTree(request.body()).at("/Messages/0").properties())
                .containsAll(json.readTree(expectedEmail).properties());
    }

    @ParameterizedTest
    @FieldSource("REFUSALS")
    void refusal_is_final(int status, String body, String reason) {
        mailjetWill(answer(status, body));

        assertThatThrownBy(this::sendAnEmail)
                .isInstanceOf(MessageRejectedException.class)
                .hasMessage(reason)
                .hasNoCause();
    }

    @ParameterizedTest
    @FieldSource("OUTAGES")
    @Timeout(15)
    void outage_is_retried(HttpHandler outage, String sdkError) {
        mailjetWill(outage);

        // OrderEventListener réessaie toute erreur autre que MessageRejectedException.
        assertThatThrownBy(this::sendAnEmail)
                .isInstanceOf(IllegalStateException.class)
                .hasMessage("Mailjet n'a pas confirmé l'e-mail : " + sdkError)
                .hasNoCause();
        assertThat(receivedRequests).as("un seul envoi par essai").hasSize(1);
    }

    /** Sur une connexion déjà ouverte, OkHttp renverrait de lui-même un e-mail que Mailjet a peut-être déjà pris. */
    @Test
    void email_is_not_sent_again_when_its_answer_is_lost() throws IOException {
        mailjetWill(exchange -> {
            boolean firstEmail = receivedRequests.size() == 1;
            if (firstEmail) {
                answer(200, ACCEPTED).handle(exchange);
            } // Au deuxième, la connexion se ferme sans réponse.
        });
        MailjetEmailSender sender = sender();
        sender.send(UUID.randomUUID(), "Commande reçue", "<p>Merci</p>");

        assertThatThrownBy(() -> sender.send(UUID.randomUUID(), "Commande reçue", "<p>Merci</p>"))
                .hasMessage("Mailjet n'a pas confirmé l'e-mail : MailjetClientCommunicationException");
        assertThat(receivedRequests).as("deux e-mails, deux envois").hasSize(2);
    }

    @ParameterizedTest
    @ValueSource(ints = {200, 400, 403, 500})
    void no_address_or_key_in_logs_or_errors(int status, CapturedOutput output) throws IOException {
        mailjetWill(answer(status, """
                {"Messages": [{"Status": "%s", "To": [{"Email": "%s"}], "Errors": [{"ErrorMessage": "%s, %s, %s"}]}]}"""
                .formatted(status == 200 ? "success" : "error", DEMO_RECIPIENT, SENDER, KEY, SECRET)));

        Throwable error = catchThrowable(this::sendAnEmail);
        LoggerFactory.getLogger(getClass()).warn("Échec du traitement avec {}", properties(DEMO_RECIPIENT), error);

        assertThat(output)
                .contains("Échec du traitement")
                .doesNotContain(KEY, SECRET, SENDER, DEMO_RECIPIENT);
    }

    @Test
    void missing_setting_is_named_and_the_others_stay_hidden() {
        assertThatThrownBy(() -> new MailjetEmailSender(properties("")))
                .hasMessageContaining("MAILJET_DEMO_RECIPIENT manque")
                .message().doesNotContain(KEY, SECRET, SENDER);
    }

    private void sendAnEmail() throws IOException {
        sender().send(UUID.randomUUID(), "Commande reçue", "<p>Merci</p>");
    }

    private MailjetEmailSender sender() throws IOException {
        return new MailjetEmailSender(properties(DEMO_RECIPIENT));
    }

    private MailjetProperties properties(String demoRecipient) {
        String url = "http://127.0.0.1:" + fakeMailjet.getAddress().getPort();
        return new MailjetProperties(url, KEY, SECRET, SENDER, demoRecipient);
    }

    private void mailjetWill(HttpHandler answer) {
        fakeMailjet.createContext("/v3.1/send", exchange -> {
            try (exchange) {
                String body = new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8);
                receivedRequests.add(new ReceivedRequest(exchange.getRequestHeaders().getFirst("Authorization"), body));
                answer.handle(exchange);
            }
        });
    }

    private static HttpHandler answer(int status, String body) {
        return exchange -> {
            exchange.sendResponseHeaders(status, 0);
            exchange.getResponseBody().write(body.getBytes(StandardCharsets.UTF_8));
        };
    }

    /** Un octet toutes les demi-secondes : seul un délai compté sur tout l'appel y met fin. */
    private static void answerWithoutEnd(HttpExchange exchange) throws IOException {
        exchange.sendResponseHeaders(200, 0);
        while (true) {
            exchange.getResponseBody().write(' ');
            exchange.getResponseBody().flush();
            LockSupport.parkNanos(Duration.ofMillis(500).toNanos());
        }
    }

    private static byte[] logo() throws IOException {
        return new ClassPathResource("email/logo.png").getContentAsByteArray();
    }

    private static String base64(byte[] content) {
        return Base64.getEncoder().encodeToString(content);
    }

    private record ReceivedRequest(String authorization, String body) {}
}
