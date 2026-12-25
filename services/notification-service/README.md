# notification-service

Le service qui prévient le client. Quand Order Service enregistre une commande, il publie un message dans RabbitMQ :
Notification le lit, le traite, et ignore un message déjà traité. Arrêtée ou en panne, elle ne bloque aucune commande :
les messages l'attendent dans sa file. Stack : **Java 21, Spring Boot 4.2, Spring AMQP** (décisions D-45 et D-46 du
[livret Scrum](../../docs/livret-scrum.md)).

> **État** : la lecture des messages, les nouveaux essais, la mise de côté et les compteurs (GF-61). Traiter une commande
> écrit pour l'instant une ligne dans le journal : l'e-mail arrive avec GF-62, l'image et le chart avec GF-63.

## Organisation

```text
notification-service/
├── pom.xml                                   dépendances et outils (détecté par la CI)
├── env.example                               modèle de configuration locale
├── src/main/resources/application.yaml       RabbitMQ, port, état de santé, journal
├── src/main/java/com/goodfood/notification/
│   ├── NotificationApplication.java          démarrage
│   ├── NotificationProperties.java           réglages propres à ce service
│   ├── events/                               lire un message, refuser ce qui est illisible
│   └── messaging/                            files, écoute, traitement, messages déjà traités
└── src/test/java/com/goodfood/notification/  tests, avec un vrai RabbitMQ
```

Les tests sont dans `src/test/java`, la place qu'attend Maven, et non dans un dossier `tests/`
([architecture §7](../../docs/architecture-technique.md#7-organisation-du-repository)).

Pour lire ce code sans connaître RabbitMQ ni Spring :

- **File** : la boîte aux lettres du service, `notification-service.events`. RabbitMQ y garde un message jusqu'à ce que le
  service dise qu'il l'a traité : c'est l'accusé de réception.
- **Échange et routing key** : Order ne connaît pas notre file. Il envoie son message à l'échange `goodfood.events`, avec la
  routing key `order.placed`, et RabbitMQ en met une copie dans chaque file liée à cette clé.
- **DLQ** (*dead letter queue*) : la file où le service met de côté un message qu'il n'arrive pas à traiter, pour qu'une
  personne le regarde.
- **`@Component`, `@Configuration`, `@Bean`** : Spring crée ces objets au démarrage et les branche lui-même. C'est pourquoi
  rien ne les appelle dans le code.
- **`@RabbitListener`** : Spring appelle cette méthode pour chaque message de la file. Si elle finit sans erreur, il envoie
  l'accusé de réception.

## Ce que devient un message

| Ce qui arrive | Ce que fait le service | Compteur (`outcome`) |
|---|---|---|
| Message lisible et neuf | Le traite, puis retient son `eventId` | `applied` |
| `eventId` déjà traité | L'ignore | `already_done` |
| Erreur pendant le traitement | L'envoie dans `notification-service.events.retry`, qui le rend 5 secondes plus tard, 3 fois au plus | `retried` |
| Encore une erreur après ces 3 nouveaux essais | Le met dans la DLQ, `notification-service.events.dlq` | `dead_lettered` |
| Message illisible, champ manquant, type ou version inconnus | Le met tout de suite dans la DLQ : réessayer ne changerait rien | `dead_lettered` |

Un message qui attend son nouvel essai ne bloque pas les suivants.

Trois limites :

- Les `eventId` déjà traités sont gardés en mémoire : après un redémarrage, un message qui revient est traité une deuxième
  fois (limite DL-45 du livret).
- La file est créée au premier démarrage du service. Un message publié avant est perdu pour lui. Ensuite, elle les garde
  tous, même quand il est arrêté.
- Supprimer `.retry` ou la DLQ pendant que le service tourne perd les messages qu'il y envoie ensuite : RabbitMQ confirme
  aussi une copie qu'aucune file ne reçoit. Arrêter le service avant ; il recrée ses files au démarrage.

Les noms et le message lu sont décrits dans
[`notification-service.v1.yaml`](../../apis/asyncapi/notification-service.v1.yaml), et les règles communes à tous les
services dans [`apis/asyncapi`](../../apis/asyncapi/README.md).

## Configuration

Les variables sont dans [`env.example`](env.example), avec le rôle de chacune. Toutes ont une valeur par défaut, faite pour
un RabbitMQ lancé sur le poste. Une valeur impossible arrête le démarrage, et la ligne `ERROR` du journal nomme la variable.

## Commandes

Il faut un [JDK 21](https://adoptium.net/temurin/releases/?version=21),
[Maven](https://maven.apache.org/install.html) 3.8.9 ou plus, qui télécharge le reste, et Docker démarré : les tests lancent
un vrai RabbitMQ, puis l'effacent. Depuis ce dossier, dans un terminal Bash (Git Bash sous Windows) :

```bash
# Tout vérifier, comme la CI : tests, couverture (target/site/jacoco/index.html) et SpotBugs, qui cherche les fautes probables
mvn verify

# Seulement la comparaison avec les contrats d'apis/, sans Docker
mvn test -Dtest=OrderEventContractTest
```

### Lancer le service seul et lui envoyer un message

1. Démarrer un RabbitMQ vide :

   ```bash
   docker run -d --rm --name notification-rabbitmq -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:4-management-alpine
   ```

2. Démarrer le service :

   ```bash
   cp env.example .env            # une seule fois ; .env est ignoré par Git
   set -a; source .env; set +a    # donne les variables à ce terminal
   mvn spring-boot:run            # Ctrl+C pour l'arrêter
   ```

3. Dans un autre terminal, toujours depuis ce dossier, lui envoyer l'exemple officiel. Lancer cette commande deux fois :

   ```bash
   docker exec -i notification-rabbitmq rabbitmqadmin publish message --exchange goodfood.events \
     --routing-key order.placed --payload-file - < ../../apis/events/examples/order-placed.v1.json
   ```

4. Lire les compteurs : un `applied`, et un `already_done` pour le doublon. Encore à zéro ? Le service a démarré avant
   RabbitMQ, et il réessaie toutes les 5 secondes : le message l'attend dans sa file.

   ```bash
   curl -s http://localhost:8081/actuator/prometheus | grep goodfood_messages
   ```

La page `http://localhost:15672` (compte `guest`, mot de passe `guest`) montre les files et leurs messages, onglet *Queues
and Streams*. À la fin, `docker stop notification-rabbitmq` arrête ce RabbitMQ et l'efface.

### Lire un message mis de côté, puis le rejouer

Il faut aussi `curl` et [`jq`](https://jqlang.org/download/), et le compte d'administration de RabbitMQ, ici `guest`. Pour
essayer, envoyer un message que le service refuse : l'exemple officiel, avec un autre identifiant et une version 2, qui
n'existe pas.

```bash
sed 's/"eventId": "..../"eventId": "0000/; s/"eventVersion": 1/"eventVersion": 2/' ../../apis/events/examples/order-placed.v1.json |
  docker exec -i notification-rabbitmq rabbitmqadmin publish message --exchange goodfood.events \
    --routing-key order.placed --payload-file -
```

1. **Le lire**, sans le retirer de la DLQ :

   ```bash
   account=guest:guest    # compte et mot de passe
   curl -s -u "$account" -H 'content-type: application/json' \
     -d '{"count":1,"ackmode":"ack_requeue_true","encoding":"auto"}' \
     http://localhost:15672/api/queues/%2F/notification-service.events.dlq/get > /tmp/dlq.json
   jq -r '.[0].properties.headers["x-error"]' /tmp/dlq.json    # la raison : Version 2 de OrderPlaced inconnue
   jq -r '.[0].payload' /tmp/dlq.json > /tmp/message.json      # son contenu, dans un fichier à part
   ```

2. **Réparer la cause.** Si la raison est « Échec après 3 nouveaux essais », le message est bon : la cause est dans le journal
   du service, aux lignes « Échec du traitement ». Sinon, c'est le message qu'il faut corriger, dans `/tmp/message.json`. Ici,
   y remettre `"eventVersion": 1`.

3. **Le remettre dans notre file.** Le compteur `applied` augmente d'un.

   ```bash
   docker exec -i notification-rabbitmq rabbitmqadmin publish message --routing-key notification-service.events \
     --payload-file - < /tmp/message.json
   ```

4. **Le retirer de la DLQ**, puis effacer les deux fichiers, qui portent l'adresse d'un client.

   ```bash
   docker exec notification-rabbitmq rabbitmqadmin get messages --queue notification-service.events.dlq \
     --ack-mode ack_requeue_false > /dev/null
   rm /tmp/dlq.json /tmp/message.json
   ```

Seul le contenu repart, sans ses en-têtes : avec `x-retry-count`, le message n'aurait plus droit qu'à un seul essai. Il va
dans notre file, et non dans `goodfood.events`, que d'autres services écoutent aussi.

Le même message peut être deux fois dans la DLQ, si RabbitMQ a confirmé la première copie trop tard. Le rejouer une fois
suffit, puis retirer les deux.

### Changer l'attente avant un nouvel essai

RabbitMQ ne change pas les réglages d'une file qui existe déjà. Changer `NOTIFICATION_RETRY_DELAY` demande donc trois étapes :

1. Arrêter le service : pendant que la file manque, un message en échec serait perdu.
2. Supprimer la file `.retry`. RabbitMQ refuse tant qu'un message y attend : il en sort seul, une fois son délai passé.

   ```bash
   docker exec notification-rabbitmq rabbitmqctl delete_queue notification-service.events.retry --if-empty
   ```

3. Relancer le service avec la nouvelle valeur : il recrée la file.

Sans la deuxième étape, le service marche mais garde l'ancien délai. Seules des lignes `PRECONDITION_FAILED` le montrent.

## Savoir si le service va bien

Sur le port 8081 :

| Adresse | Ce qu'elle dit |
|---|---|
| `/actuator/health/readiness` | `UP` quand le service est connecté à RabbitMQ |
| `/actuator/health/liveness` | `UP` tant qu'il écoute sa file ou réessaie de joindre RabbitMQ. `DOWN` : l'écoute s'est arrêtée pour de bon, Kubernetes doit le relancer |
| `/actuator/prometheus` | Les métriques, dont `goodfood_messages_handled_total`, par type de message et par issue |

Le journal est en JSON, une ligne par événement. Les lignes écrites pendant le traitement d'un message portent son `eventId`,
son `orderId` et son `correlationId` : chercher la valeur du `correlationId` pour suivre une commande d'un service à l'autre.
Un message refusé dès la lecture (illisible, incomplet ou d'une version inconnue) n'a pas ces champs : le chercher dans la
DLQ. Le journal ne montre ni le client, ni son adresse, ni le contenu du message.

| Dans le journal | Cause | Que faire |
|---|---|---|
| `Connection refused` | RabbitMQ est arrêté, ou l'adresse est fausse | Le démarrer, ou corriger `SPRING_RABBITMQ_ADDRESSES`. Le service attend RabbitMQ et repart seul |
| `ACCESS_REFUSED`, et le service s'arrête | RabbitMQ refuse le compte : arrêt en quelques secondes. Ou il manque au compte un droit pour créer les files : le service n'est jamais prêt, et s'arrête après une minute et demie | Corriger le compte dans `SPRING_RABBITMQ_ADDRESSES`, ou ses droits. La ligne nomme la file ou l'échange refusé |
| `ACCESS_REFUSED`, et le service a l'air sain | Un droit a été retiré après la création des files : des messages ne passent plus. Si c'est celui d'écrire dans `goodfood.dlx`, RabbitMQ redonne sans arrêt au service le message à mettre de côté : rien n'est perdu, mais le journal se remplit très vite et un cœur est occupé | Rendre le droit : la ligne nomme la file ou l'échange refusé. Si le journal dit seulement `Channel closed by application`, chercher la ligne `ACCESS_REFUSED` |
| `PRECONDITION_FAILED` | Une file ou un échange existe déjà, avec d'autres réglages | Pour `.retry`, suivre « Changer l'attente avant un nouvel essai ». Pour un échange, comparer avec les autres services : ils doivent tous le déclarer pareil |
| `Message mis en DLQ` | La raison est à la fin de la ligne | Suivre « Lire un message mis de côté, puis le rejouer » |
