# notification-service

Commandes et règles : @README.md

- Starter RabbitMQ : `spring-boot-starter-rabbitmq`. Depuis Spring Boot 4.2, `spring-boot-starter-amqp` désigne un autre protocole (AMQP 1.0), sans `@RabbitListener`.
- Recopier un message (vers `.retry` ou la DLQ) : toujours par `OrderEventListener.copyTo`. Un message reçu a perdu sa marque « persistant » : recopié tel quel, il disparaît si RabbitMQ redémarre. Et l'écoute ne doit finir qu'après la confirmation de la copie : avant, une copie ratée perdrait le message.
- Une erreur qui sort d'`OrderEventHandler` est écrite dans le journal, avec son texte et sa trace. Ne pas laisser sortir celle d'une bibliothèque qui recopie le contenu du message, comme Jackson (voir `MessageEnvelope.parse`) : il porte l'adresse du client.
- `ProcessedEvents` est en mémoire et n'est pas prévu pour plusieurs threads. `concurrency` reste à 1, et le service à un seul pod.
- Tests : un seul contexte Spring avec RabbitMQ. Deux services démarrés ensemble liraient la même file, et chacun prendrait des messages de l'autre.
