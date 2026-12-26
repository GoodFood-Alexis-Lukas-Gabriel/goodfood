package com.goodfood.notification.email.mailjet;

import com.goodfood.notification.email.IEmailSender;
import com.goodfood.notification.events.MessageRejectedException;
import com.mailjet.client.ClientOptions;
import com.mailjet.client.MailjetClient;
import com.mailjet.client.errors.MailjetClientRequestException;
import com.mailjet.client.errors.MailjetException;
import com.mailjet.client.transactional.Attachment;
import com.mailjet.client.transactional.SendContact;
import com.mailjet.client.transactional.SendEmailsRequest;
import com.mailjet.client.transactional.TransactionalEmail;
import com.mailjet.client.transactional.response.MessageResult;
import com.mailjet.client.transactional.response.SendEmailError;
import com.mailjet.client.transactional.response.SentMessageStatus;
import java.io.IOException;
import java.time.Duration;
import java.util.Arrays;
import java.util.Base64;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import okhttp3.OkHttpClient;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.core.io.ClassPathResource;

/**
 * Envoie par Mailjet, toujours à l'adresse de démonstration. Un refus est définitif (MessageRejectedException) ; une panne
 * peut passer au nouvel essai (IllegalStateException).
 */
public final class MailjetEmailSender implements IEmailSender {

    private static final Logger log = LoggerFactory.getLogger(MailjetEmailSender.class);

    /** Moins que les 20 s que le service a pour s'arrêter (RabbitMqConfiguration). */
    private static final Duration SEND_TIMEOUT = Duration.ofSeconds(10);

    private static final int FIRST_HTTP_ERROR = 400;

    private static final String REFUSED = "Mailjet a refusé l'e-mail : ";
    private static final String UNREADABLE_ANSWER = "Réponse de Mailjet illisible : l'e-mail est peut-être parti";

    private final MailjetClient mailjet;
    private final SendContact sender;
    private final SendContact demoRecipient;
    private final Attachment logo;

    public MailjetEmailSender(MailjetProperties properties) throws IOException {
        properties.requireAll();
        OkHttpClient http = new OkHttpClient.Builder()
                .callTimeout(SEND_TIMEOUT)
                // Les nouveaux essais sont ceux d'OrderEventListener, comptés et bornés. Un cas échappe à ce réglage : après
                // un 503 avec « Retry-After: 0 », OkHttp renvoie l'e-mail une fois, dans la même campagne.
                .retryOnConnectionFailure(false)
                .build();
        mailjet = new MailjetClient(ClientOptions.builder()
                .baseUrl(properties.baseUrl())
                .apiKey(properties.apiKey())
                .apiSecretKey(properties.apiSecret())
                .okHttpClient(http)
                .build());
        sender = new SendContact(properties.sender(), "GoodFood");
        demoRecipient = new SendContact(properties.demoRecipient());
        logo = readLogo();
    }

    @Override
    public void send(UUID eventId, String subject, String html) {
        MessageResult result = post(TransactionalEmail.builder()
                .from(sender)
                .to(demoRecipient)
                .subject(subject)
                .htmlPart(html)
                .inlinedAttachment(logo)
                .customID(eventId.toString())
                // Une campagne par message : Mailjet doit refuser de l'envoyer deux fois à la même adresse (DL-45 du livret).
                .customCampaign(eventId.toString())
                .deduplicateCampaign(true)
                .build());
        if (result.getStatus() == SentMessageStatus.ERROR) {
            throw new MessageRejectedException(REFUSED + errorCodesOf(result));
        }
        if (result.getStatus() != SentMessageStatus.SUCCESS) {
            throw new MessageRejectedException(UNREADABLE_ANSWER);
        }
        log.info("E-mail accepté par Mailjet : {}", subject);
    }

    /** Ni le texte ni la cause des erreurs du SDK ne sortent d'ici : ils recopient la réponse, qui peut citer une adresse. */
    private MessageResult post(TransactionalEmail email) {
        try {
            return SendEmailsRequest.builder().message(email).build().sendWith(mailjet).getMessages()[0];
        } catch (MailjetClientRequestException answer) {
            boolean refused = answer.getStatusCode() >= FIRST_HTTP_ERROR;
            throw new MessageRejectedException(refused ? REFUSED + "HTTP " + answer.getStatusCode() : UNREADABLE_ANSWER);
        } catch (MailjetException outage) {
            throw new IllegalStateException("Mailjet n'a pas confirmé l'e-mail : " + outage.getClass().getSimpleName());
        } catch (RuntimeException unreadable) {
            throw new MessageRejectedException(UNREADABLE_ANSWER);
        }
    }

    /** Des codes comme mj-0013, expliqués dans la documentation de Mailjet. */
    private static String errorCodesOf(MessageResult result) {
        return Stream.ofNullable(result.getErrors())
                .flatMap(Arrays::stream)
                .map(SendEmailError::getErrorCode)
                .collect(Collectors.joining(", "));
    }

    /** Joint à chaque e-mail : les templates l'affichent avec « cid:logo ». */
    private static Attachment readLogo() throws IOException {
        byte[] image = new ClassPathResource("email/logo.png").getContentAsByteArray();
        return Attachment.builder()
                .filename("logo.png")
                .contentType("image/png")
                .contentID("logo")
                .base64Content(Base64.getEncoder().encodeToString(image))
                .build();
    }
}
