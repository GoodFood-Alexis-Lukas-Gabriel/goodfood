package com.goodfood.notification.email.content;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import org.springframework.core.io.ClassPathResource;

/** Les e-mails écrits par les tests : à ouvrir dans un navigateur, et à passer dans Mailpit (README). */
final class EmailPreview {

    private static final Path DIRECTORY = Path.of("target/email-preview");

    private EmailPreview() {}

    static void write(String fileName, String html) throws IOException {
        Files.createDirectories(DIRECTORY);
        Files.writeString(DIRECTORY.resolve(fileName), html.replace("cid:logo", "logo.png"));
        Files.write(DIRECTORY.resolve("logo.png"), new ClassPathResource("email/logo.png").getContentAsByteArray());
    }
}
