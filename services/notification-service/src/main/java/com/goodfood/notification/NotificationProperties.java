package com.goodfood.notification;

import java.time.Duration;
import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.context.properties.bind.DefaultValue;
import org.springframework.util.Assert;

/**
 * Les réglages propres à ce service, avec leur valeur par défaut. Une valeur impossible arrête le démarrage.
 *
 * @param retryDelay attente avant un nouvel essai
 * @param maxRetries nouveaux essais avant la mise en DLQ : avec 3, un message est essayé 4 fois en tout
 * @param provider qui envoie les e-mails
 */
@ConfigurationProperties("notification")
public record NotificationProperties(
        @DefaultValue("5s") Duration retryDelay,
        @DefaultValue("3") int maxRetries,
        @DefaultValue("mock") EmailProvider provider) {

    /** MOCK n'envoie rien : il écrit une ligne dans le journal. */
    public enum EmailProvider {
        MOCK,
        MAILJET
    }

    public NotificationProperties {
        long retryDelayMs = retryDelay.toMillis();
        // RabbitMQ reçoit ce délai en millisecondes, dans un entier.
        boolean delayFitsRabbitMq = retryDelayMs > 0 && retryDelayMs <= Integer.MAX_VALUE;
        Assert.isTrue(delayFitsRabbitMq, "NOTIFICATION_RETRY_DELAY doit être compris entre 1 ms et 24 jours");
        Assert.isTrue(maxRetries >= 0, "NOTIFICATION_MAX_RETRIES ne peut pas être négatif");
    }
}
