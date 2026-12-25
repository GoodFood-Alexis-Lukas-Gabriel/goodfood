package com.goodfood.notification.email;

import java.util.UUID;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

/** N'envoie rien. */
public class MockEmailSender implements EmailSender {

    private static final Logger log = LoggerFactory.getLogger(MockEmailSender.class);

    @Override
    public void send(UUID eventId, String subject, String html) {
        log.info("E-mail simulé, rien n'est envoyé : {}", subject);
    }
}
