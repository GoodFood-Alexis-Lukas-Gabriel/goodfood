package com.goodfood.notification;

import com.goodfood.notification.email.IEmailSender;
import com.goodfood.notification.email.mailjet.MailjetEmailSender;
import com.goodfood.notification.email.mailjet.MailjetProperties;
import com.goodfood.notification.email.mock.MockEmailSender;
import java.io.IOException;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.context.properties.EnableConfigurationProperties;
import org.springframework.context.annotation.Bean;

@SpringBootApplication
@EnableConfigurationProperties({NotificationProperties.class, MailjetProperties.class})
public class NotificationApplication {

    public static void main(String[] args) {
        SpringApplication.run(NotificationApplication.class, args);
    }

    /** De vrais e-mails partent seulement si NOTIFICATION_PROVIDER le demande : avoir les clés ne suffit pas. */
    @Bean
    IEmailSender emailSender(NotificationProperties notification, MailjetProperties mailjet) throws IOException {
        return switch (notification.provider()) {
            case MOCK -> new MockEmailSender();
            case MAILJET -> new MailjetEmailSender(mailjet);
        };
    }
}
