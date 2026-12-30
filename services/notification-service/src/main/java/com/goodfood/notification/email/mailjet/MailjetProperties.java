package com.goodfood.notification.email.mailjet;

import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.context.properties.bind.DefaultValue;
import org.springframework.util.Assert;

/**
 * Les réglages de Mailjet, exigés seulement quand NOTIFICATION_PROVIDER vaut mailjet.
 *
 * @param baseUrl adresse de l'API de Mailjet, que les tests remplacent par celle d'un faux serveur
 * @param sender adresse qui envoie, validée chez Mailjet
 * @param demoRecipient adresse qui reçoit les e-mails de tous les clients (décision D-47 du livret)
 */
@ConfigurationProperties("mailjet")
public record MailjetProperties(
        @DefaultValue("https://api.mailjet.com") String baseUrl,
        String apiKey,
        String apiSecret,
        String sender,
        String demoRecipient) {

    /** L'erreur nomme la variable qui manque, jamais la valeur des autres. */
    void requireAll() {
        Assert.hasText(apiKey, "MAILJET_API_KEY manque : elle est exigée avec NOTIFICATION_PROVIDER=mailjet");
        Assert.hasText(apiSecret, "MAILJET_API_SECRET manque : elle est exigée avec NOTIFICATION_PROVIDER=mailjet");
        Assert.hasText(sender, "MAILJET_SENDER manque : elle est exigée avec NOTIFICATION_PROVIDER=mailjet");
        Assert.hasText(demoRecipient, "MAILJET_DEMO_RECIPIENT manque : elle est exigée avec NOTIFICATION_PROVIDER=mailjet");
    }

    /** Un record montre toutes ses valeurs : écrit par erreur dans un journal, il donnerait la clé. */
    @Override
    public String toString() {
        return "MailjetProperties[valeurs masquées]";
    }
}
