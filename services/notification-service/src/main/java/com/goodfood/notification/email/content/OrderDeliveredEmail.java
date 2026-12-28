package com.goodfood.notification.email.content;

import com.goodfood.notification.email.IOrderEmail;
import com.goodfood.notification.events.MessageEnvelope;
import java.util.Map;
import org.springframework.stereotype.Component;

/**
 * « Commande livrée », avec une demande d'avis : le client répond à l'e-mail. Le contenu propre au message (livraison et
 * livreur) n'est pas lu : l'e-mail n'en montre rien.
 */
@Component
public class OrderDeliveredEmail implements IOrderEmail {

    private final EmailTemplates templates;

    OrderDeliveredEmail(EmailTemplates templates) {
        this.templates = templates;
    }

    @Override
    public String eventType() {
        return "DeliveryCompleted";
    }

    @Override
    public String subject() {
        return "Votre commande GoodFood est livrée";
    }

    @Override
    public String html(MessageEnvelope envelope) {
        return templates.fill("order-delivered", envelope, Map.of());
    }
}
