package com.goodfood.notification.email.content;

import com.goodfood.notification.email.IOrderEmail;
import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.OrderPlaced;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.util.Locale;
import java.util.Map;
import org.springframework.stereotype.Component;
import org.thymeleaf.ITemplateEngine;
import org.thymeleaf.context.Context;

/** « Commande reçue ». Elle n'est pas encore payée : l'e-mail ne doit pas le laisser croire. */
@Component
public class OrderReceivedEmail implements IOrderEmail {

    /** Par exemple « 18 décembre 2026, 13 h 30 ». \u00a0 : une espace où la ligne ne se coupe pas. */
    private static final DateTimeFormatter ORDER_DATE =
            DateTimeFormatter.ofPattern("d MMMM yyyy, H'\u00a0h\u00a0'mm", Locale.FRANCE).withZone(ZoneId.of("Europe/Paris"));

    private final ITemplateEngine templates;

    OrderReceivedEmail(ITemplateEngine templates) {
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
        Map<String, Object> values = Map.of(
                "restaurantName", order.restaurantName(),
                "orderDate", ORDER_DATE.format(envelope.occurredAt()),
                "orderId", envelope.orderId(),
                "items", order.items(),
                "totalAmount", order.totalAmount());
        return templates.process("order-received", new Context(Locale.FRANCE, values));
    }
}
