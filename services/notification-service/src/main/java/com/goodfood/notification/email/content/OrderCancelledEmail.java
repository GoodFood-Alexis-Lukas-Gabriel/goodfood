package com.goodfood.notification.email.content;

import com.goodfood.notification.email.IOrderEmail;
import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.OrderCancelled;
import java.util.Map;
import org.springframework.stereotype.Component;

/**
 * « Commande annulée ». Le client a pu être débité quand même, si le paiement est confirmé après l'annulation (décision
 * D-27 du livret) : l'e-mail ne doit pas dire le contraire.
 */
@Component
public class OrderCancelledEmail implements IOrderEmail {

    private final EmailTemplates templates;

    OrderCancelledEmail(EmailTemplates templates) {
        this.templates = templates;
    }

    @Override
    public String eventType() {
        return "OrderCancelled";
    }

    @Override
    public String subject() {
        return "Votre commande GoodFood est annulée";
    }

    @Override
    public String html(MessageEnvelope envelope) {
        OrderCancelled cancellation = envelope.payloadAs(OrderCancelled.class);
        return templates.fill("order-cancelled", envelope, Map.of("explanation", explanationOf(cancellation.reason())));
    }

    /** Une raison que le contrat ne cite pas encore ne bloque pas l'e-mail : le client doit savoir que rien n'arrivera. */
    private static String explanationOf(String reason) {
        return switch (reason) {
            case "PAYMENT_FAILED" -> "Le paiement n'a pas pu être effectué.";
            case "PAYMENT_TIMEOUT" -> "Nous n'avons pas reçu à temps la confirmation du paiement.";
            default -> "Nous n'avons pas pu traiter votre commande jusqu'au bout.";
        };
    }
}
