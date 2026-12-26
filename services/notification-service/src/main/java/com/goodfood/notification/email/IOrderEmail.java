package com.goodfood.notification.email;

import com.goodfood.notification.events.MessageEnvelope;

/** Un e-mail à propos d'une commande. Une classe par type de message : Spring les donne toutes à OrderEventHandler. */
public interface IOrderEmail {

    /** Le type du message qui déclenche cet e-mail. */
    String eventType();

    String subject();

    String html(MessageEnvelope envelope);
}
