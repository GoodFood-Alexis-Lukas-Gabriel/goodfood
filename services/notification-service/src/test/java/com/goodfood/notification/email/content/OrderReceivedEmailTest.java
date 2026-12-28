package com.goodfood.notification.email.content;

import static com.goodfood.notification.messaging.OrderEventContractTest.ORDER_PLACED_EXAMPLE;
import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.MessageRejectedException;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.autoconfigure.ImportAutoConfiguration;
import org.springframework.boot.thymeleaf.autoconfigure.ThymeleafAutoConfiguration;
import org.springframework.core.io.ClassPathResource;
import org.springframework.test.context.junit.jupiter.SpringJUnitConfig;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.node.ObjectNode;

/** Ce que dit l'e-mail « commande reçue », écrit à partir de l'exemple officiel du contrat. */
@SpringJUnitConfig(OrderReceivedEmail.class)
@ImportAutoConfiguration(ThymeleafAutoConfiguration.class)
class OrderReceivedEmailTest {

    private static final Path PREVIEW_DIRECTORY = Path.of("target/email-preview");

    private final ObjectNode message = (ObjectNode) JsonMapper.shared().readTree(ORDER_PLACED_EXAMPLE);

    private final ObjectNode payload = (ObjectNode) message.get("payload");

    @Autowired
    private OrderReceivedEmail email;

    @Test
    void says_received_and_never_paid() throws IOException {
        String html = email.html(envelope());

        writePreview(html);
        assertThat(email.subject()).isEqualTo("Votre commande GoodFood est reçue");
        assertThat(html)
                .contains("Votre commande est reçue")
                .contains("GoodFood Lille Centre")
                .contains("Commande du 18 décembre 2026, 13\u00a0h\u00a030")
                .contains("N° 0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90")
                .contains("2 × Burger classique", "23,80\u00a0€")
                .contains("1 × Frites", "3,50\u00a0€")
                .contains("27,30\u00a0€")
                .contains("Le paiement est en cours de traitement")
                .doesNotContainIgnoringCase("payée")
                .doesNotContainIgnoringCase("confirmée");
        // Tous les e-mails arrivent à la même adresse de démonstration : rien n'y dit qui a commandé ni où ça part.
        assertThat(html).doesNotContain(
                payload.get("customerId").asString(),
                payload.at("/pickupAddress/street").asString(),
                payload.at("/deliveryAddress/street").asString());
    }

    @Test
    void product_name_is_escaped() {
        ((ObjectNode) payload.at("/items/0")).put("productName", "<script>alert('menu')</script>");

        assertThat(email.html(envelope()))
                .contains("2 × &lt;script&gt;")
                .doesNotContain("<script>");
    }

    @ParameterizedTest
    @ValueSource(strings = {"restaurantName", "items", "totalAmount"})
    void incomplete_order_is_refused(String missingField) {
        payload.remove(missingField);

        assertThatThrownBy(() -> email.html(envelope()))
                .isInstanceOf(MessageRejectedException.class)
                .hasMessage("Contenu de OrderPlaced illisible ou incomplet")
                .hasNoCause();
    }

    private MessageEnvelope envelope() {
        return MessageEnvelope.read(message.toString().getBytes(StandardCharsets.UTF_8));
    }

    /** À ouvrir dans un navigateur, et à passer dans Mailpit (README). */
    private static void writePreview(String html) throws IOException {
        Files.createDirectories(PREVIEW_DIRECTORY);
        Files.writeString(PREVIEW_DIRECTORY.resolve("order-received.html"), html.replace("cid:logo", "logo.png"));
        Files.write(PREVIEW_DIRECTORY.resolve("logo.png"), new ClassPathResource("email/logo.png").getContentAsByteArray());
    }
}
