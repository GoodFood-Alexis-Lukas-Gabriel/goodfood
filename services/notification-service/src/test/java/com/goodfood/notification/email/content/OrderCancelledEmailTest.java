package com.goodfood.notification.email.content;

import static com.goodfood.notification.messaging.OrderEventContractTest.ORDER_CANCELLED_EXAMPLE;
import static com.goodfood.notification.messaging.OrderEventContractTest.ORDER_CANCELLED_SCHEMA;
import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.junit.jupiter.params.provider.Arguments.arguments;

import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.MessageRejectedException;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.regex.MatchResult;
import java.util.regex.Pattern;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.Arguments;
import org.junit.jupiter.params.provider.FieldSource;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.autoconfigure.ImportAutoConfiguration;
import org.springframework.boot.thymeleaf.autoconfigure.ThymeleafAutoConfiguration;
import org.springframework.test.context.junit.jupiter.SpringJUnitConfig;
import org.springframework.web.util.HtmlUtils;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.node.ObjectNode;

/** Ce que dit l'e-mail « commande annulée », écrit à partir de l'exemple officiel du contrat. */
@SpringJUnitConfig({OrderCancelledEmail.class, EmailTemplates.class})
@ImportAutoConfiguration(ThymeleafAutoConfiguration.class)
class OrderCancelledEmailTest {

    private static final String GENERAL_EXPLANATION = "Nous n'avons pas pu traiter votre commande jusqu'au bout.";

    static final List<Arguments> EXPLANATIONS = List.of(
            arguments("PAYMENT_FAILED", "Le paiement n'a pas pu être effectué."),
            arguments("PAYMENT_TIMEOUT", "Nous n'avons pas reçu à temps la confirmation du paiement."),
            arguments("RAISON_INCONNUE", GENERAL_EXPLANATION));

    private final ObjectNode message = (ObjectNode) JsonMapper.shared().readTree(ORDER_CANCELLED_EXAMPLE);

    private final ObjectNode payload = (ObjectNode) message.get("payload");

    @Autowired
    private OrderCancelledEmail email;

    @Test
    void says_cancelled_without_showing_the_customer() throws IOException {
        String html = email.html(envelope());

        EmailPreview.write("order-cancelled.html", html);
        assertThat(email.subject()).isEqualTo("Votre commande GoodFood est annulée");
        assertThat(html)
                .contains("<title>Votre commande est annulée</title>", "Votre commande est annulée</td>")
                .contains("Votre commande a été annulée : elle ne vous sera pas livrée.")
                .contains("Annulée le 18 décembre 2026, 13\u00a0h\u00a030")
                .contains("N° 0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90")
                .doesNotContain(payload.get("customerId").asString());
    }

    @ParameterizedTest
    @FieldSource("EXPLANATIONS")
    void every_reason_is_explained_and_promises_a_refund(String reason, String explanation) {
        assertThat(textFor(reason))
                .contains(explanation)
                .doesNotContain(reason)
                .contains("nous vous rembourserons")
                // Dire que rien n'a été débité serait parfois faux (décision D-27 du livret).
                .doesNotContainIgnoringCase("débité")
                .doesNotContainIgnoringCase("prélevé");
    }

    /**
     * Une raison ajoutée au contrat sans sa phrase recevrait la phrase générale, sans que rien ne le montre. Deux limites :
     * une raison sans tiret bas n'est pas vue ici, et rien ne compare le contrat à la Saga, qui envoie ces raisons (dette
     * DL-14 du livret).
     */
    @Test
    void every_reason_of_the_contract_has_its_own_explanation() {
        String description = JsonMapper.shared().readTree(ORDER_CANCELLED_SCHEMA)
                .at("/allOf/1/properties/payload/properties/reason/description").asString();
        List<String> reasons =
                Pattern.compile("[A-Z]+(_[A-Z]+)+").matcher(description).results().map(MatchResult::group).toList();

        assertThat(reasons)
                .isNotEmpty()
                .allSatisfy(reason -> assertThat(textFor(reason)).doesNotContain(GENERAL_EXPLANATION));
    }

    @Test
    void cancellation_without_reason_is_refused() {
        payload.remove("reason");

        assertThatThrownBy(() -> email.html(envelope()))
                .isInstanceOf(MessageRejectedException.class)
                .hasMessage("Contenu de OrderCancelled illisible ou incomplet")
                .hasNoCause();
    }

    /** Le texte tel que le client le lit : dans le HTML, Thymeleaf écrit une apostrophe « &#39; ». */
    private String textFor(String reason) {
        payload.put("reason", reason);
        return HtmlUtils.htmlUnescape(email.html(envelope()));
    }

    private MessageEnvelope envelope() {
        return MessageEnvelope.read(message.toString().getBytes(StandardCharsets.UTF_8));
    }
}
