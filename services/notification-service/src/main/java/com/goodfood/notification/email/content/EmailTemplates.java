package com.goodfood.notification.email.content;

import com.goodfood.notification.events.MessageEnvelope;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.util.Locale;
import java.util.Map;
import org.springframework.stereotype.Component;
import org.thymeleaf.ITemplateEngine;
import org.thymeleaf.context.Context;

/** Remplit le template d'un e-mail, avec ce que tous montrent : le numéro de la commande et la date du message. */
@Component
class EmailTemplates {

    /** Par exemple « 18 décembre 2026, 13 h 30 ». \u00a0 : une espace où la ligne ne se coupe pas. */
    private static final DateTimeFormatter EVENT_DATE =
            DateTimeFormatter.ofPattern("d MMMM yyyy, H'\u00a0h\u00a0'mm", Locale.FRANCE).withZone(ZoneId.of("Europe/Paris"));

    private final ITemplateEngine engine;

    EmailTemplates(ITemplateEngine engine) {
        this.engine = engine;
    }

    /**
     * @param template le nom d'un fichier de resources/templates, sans .html
     * @param ownValues ce que cet e-mail est seul à montrer
     */
    String fill(String template, MessageEnvelope envelope, Map<String, Object> ownValues) {
        Context values = new Context(Locale.FRANCE, ownValues);
        values.setVariable("orderId", envelope.orderId());
        values.setVariable("eventDate", EVENT_DATE.format(envelope.occurredAt()));
        return engine.process(template, values);
    }
}
