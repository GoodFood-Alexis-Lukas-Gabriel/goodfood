package com.goodfood.notification.email.content;

import static com.goodfood.notification.messaging.OrderEventContractTest.DELIVERY_COMPLETED_EXAMPLE;
import static org.assertj.core.api.Assertions.assertThat;

import com.goodfood.notification.events.MessageEnvelope;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.autoconfigure.ImportAutoConfiguration;
import org.springframework.boot.thymeleaf.autoconfigure.ThymeleafAutoConfiguration;
import org.springframework.test.context.junit.jupiter.SpringJUnitConfig;

/** Ce que dit l'e-mail « commande livrée », écrit à partir de l'exemple officiel du contrat. */
@SpringJUnitConfig({OrderDeliveredEmail.class, EmailTemplates.class})
@ImportAutoConfiguration(ThymeleafAutoConfiguration.class)
class OrderDeliveredEmailTest {

    @Autowired
    private OrderDeliveredEmail email;

    @Test
    void says_delivered_and_asks_for_an_answer() throws IOException {
        MessageEnvelope envelope = MessageEnvelope.read(DELIVERY_COMPLETED_EXAMPLE.getBytes(StandardCharsets.UTF_8));

        String html = email.html(envelope);

        EmailPreview.write("order-delivered.html", html);
        assertThat(email.subject()).isEqualTo("Votre commande GoodFood est livrée");
        assertThat(html)
                .contains("<title>Votre commande est livrée</title>", "Votre commande est livrée</td>")
                .contains("Votre commande a été livrée. Bon appétit !")
                .contains("Livrée le 18 décembre 2026, 14\u00a0h\u00a010")
                .contains("N° 0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90")
                .contains("répondez à cet e-mail")
                // L'avis se donne en répondant : aucune page n'existe pour le recevoir.
                .doesNotContain("href")
                .doesNotContain(
                        envelope.payload().get("courierId").asString(),
                        envelope.payload().get("deliveryId").asString());
    }
}
