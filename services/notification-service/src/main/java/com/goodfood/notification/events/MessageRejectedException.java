package com.goodfood.notification.events;

/** Message qu'aucun nouvel essai ne rendra traitable : il est mis de côté tout de suite. */
public class MessageRejectedException extends RuntimeException {

    /** La raison se lit dans le journal et sur le message mis de côté : jamais le payload. */
    public MessageRejectedException(String reason) {
        super(reason);
    }
}
