# notification-service

Commandes et règles : @README.md

- Starter RabbitMQ : `spring-boot-starter-rabbitmq`. Depuis Spring Boot 4.2, `spring-boot-starter-amqp` désigne un autre protocole (AMQP 1.0), sans `@RabbitListener`.
- Recopier un message (vers `.retry` ou la DLQ) : toujours par `OrderEventListener.copyTo`. Un message reçu a perdu sa marque « persistant » : recopié tel quel, il disparaît si RabbitMQ redémarre. Et l'écoute ne doit finir qu'après la confirmation de la copie : avant, une copie ratée perdrait le message.
- Une erreur qui sort d'`OrderEventHandler` est écrite dans le journal, avec son texte et sa trace. Ne pas laisser sortir celle d'une bibliothèque qui recopie ce qu'elle a lu : Jackson (voir `MessageEnvelope.parse`) montre l'adresse du client, le SDK de Mailjet (voir `MailjetEmailSender.post`) celle du destinataire.
- Aucun test ni essai n'appelle Mailjet : un faux serveur local ou Mailpit. Un vrai envoi se fait seulement sur demande d'un membre, qui tape lui-même ses clés.
- Le template d'un e-mail n'est pas une page web : tableaux, styles sur chaque balise, ni `flex` ni `<style>` ([recherche](../../docs/recherches/html-emails.md)). L'habillage commun est dans `email-layout.html` ; un `order-*.html` ne contient que son propre contenu. Les lignes de tableau qu'il ajoute portent leur propre style : une couleur ou une police changée dans l'habillage se change aussi là. Après un changement, refaire « Vérifier l'e-mail avec Mailpit » du README.
- `ProcessedEvents` est en mémoire et n'est pas prévu pour plusieurs threads. `concurrency` reste à 1, et le service à un seul pod.
- Tests : un seul contexte Spring avec RabbitMQ. Deux services démarrés ensemble liraient la même file, et chacun prendrait des messages de l'autre.
