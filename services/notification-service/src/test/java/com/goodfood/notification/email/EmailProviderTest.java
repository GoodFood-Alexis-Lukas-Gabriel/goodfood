package com.goodfood.notification.email;

import static org.assertj.core.api.Assertions.assertThat;

import com.goodfood.notification.NotificationApplication;
import com.goodfood.notification.email.mailjet.MailjetEmailSender;
import com.goodfood.notification.email.mock.MockEmailSender;
import org.junit.jupiter.api.Test;
import org.springframework.boot.test.context.runner.ApplicationContextRunner;
import org.springframework.core.env.StandardEnvironment;

/** Qui envoie les e-mails, selon la configuration. Le service est assemblé en entier, mais n'écoute pas RabbitMQ. */
class EmailProviderTest {

    private final ApplicationContextRunner service = new ApplicationContextRunner()
            .withUserConfiguration(NotificationApplication.class)
            // Sans les variables du terminal : NOTIFICATION_PROVIDER y est peut-être déjà réglée.
            .withInitializer(context -> context.getEnvironment().getPropertySources()
                    .remove(StandardEnvironment.SYSTEM_ENVIRONMENT_PROPERTY_SOURCE_NAME))
            .withPropertyValues(
                    "spring.rabbitmq.listener.simple.auto-startup=false",
                    "mailjet.api-key=cle-de-test",
                    "mailjet.api-secret=secret-de-test",
                    "mailjet.sender=envoi@goodfood.example",
                    "mailjet.demo-recipient=demo@goodfood.example");

    /** Même avec les clés en place : un essai de charge ne doit pas vider le quota d'e-mails de Mailjet. */
    @Test
    void mock_is_the_default() {
        service.run(context ->
                assertThat(context).getBean(IEmailSender.class).isInstanceOf(MockEmailSender.class));
    }

    @Test
    void mailjet_is_used_when_chosen() {
        service.withPropertyValues("notification.provider=mailjet").run(context ->
                assertThat(context).getBean(IEmailSender.class).isInstanceOf(MailjetEmailSender.class));
    }
}
