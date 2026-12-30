package com.goodfood.notification.email.content;

import com.goodfood.notification.email.IOrderEmail;
import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.OrderPlaced;
import java.util.Map;
import org.springframework.stereotype.Component;

/** « Commande reçue ». Elle n'est pas encore payée : l'e-mail ne doit pas le laisser croire. */
@Component
public class OrderReceivedEmail implements IOrderEmail {

    private final EmailTemplates templates;

    OrderReceivedEmail(EmailTemplates templates) {
        this.templates = templates;
    }

    @Override
    public String eventType() {
        return "OrderPlaced";
    }

    @Override
    public String subject() {
        return "Votre commande GoodFood est reçue";
    }

    @Override
    public String html(MessageEnvelope envelope) {
        OrderPlaced order = envelope.payloadAs(OrderPlaced.class);
        return templates.fill("order-received", envelope, Map.of(
                "restaurantName", order.restaurantName(),
                "items", order.items(),
                "totalAmount", order.totalAmount()));
    }
}
