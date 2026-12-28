package com.goodfood.notification.email;

import java.util.UUID;

public interface IEmailSender {

    /**
     * Finir sans erreur veut dire que l'e-mail est pris en charge.
     *
     * @param eventId le message à l'origine de l'e-mail : le même identifiant ne doit donner qu'un seul e-mail
     */
    void send(UUID eventId, String subject, String html);
}
