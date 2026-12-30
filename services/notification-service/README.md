# notification-service

Le service qui prévient le client. Order Service publie un message dans RabbitMQ quand une commande est passée ou annulée,
Delivery Service quand elle est livrée : Notification le lit et envoie l'e-mail qui correspond. Arrêtée ou en panne, elle ne
bloque aucune commande : les messages l'attendent dans sa file. Stack : **Java 21, Spring Boot 4.2, Spring AMQP, Thymeleaf,
Mailjet** (décisions D-45 à D-48 du [livret Scrum](../../docs/livret-scrum.md)).

> **État** : les trois e-mails sont écrits (GF-62, GF-100). Par défaut, rien ne part : un simulateur écrit une ligne dans le
> journal à la place de Mailjet. Le service tourne dans le cluster avec les autres (GF-63), où seul « commande reçue » se
> déclenche : Order ne publie pas encore l'annulation (décision D-26), ni Delivery la livraison.

## Organisation

```text
notification-service/
├── pom.xml                                   dépendances et outils (détecté par la CI)
├── env.example                               modèle de configuration locale
├── Dockerfile                                image, construite par la CD
├── src/main/resources/
│   ├── application.yaml                      RabbitMQ, port, état de santé, journal
│   ├── templates/email-layout.html           l'habillage commun : logo, bandeau, cadre, pied
│   ├── templates/order-*.html                le contenu propre à chaque e-mail
│   └── email/logo.png                        le logo, joint à chaque e-mail
├── src/main/java/com/goodfood/notification/
│   ├── NotificationApplication.java          démarrage, choix entre Mailjet et le simulateur
│   ├── NotificationProperties.java           réglages propres à ce service
│   ├── email/                                deux interfaces : envoyer un e-mail, écrire un e-mail
│   │   ├── content/                          ce que dit chaque e-mail
│   │   ├── mailjet/                          l'envoi par Mailjet et ses réglages
│   │   └── mock/                             le simulateur, qui n'envoie rien
│   ├── events/                               lire un message, refuser ce qui est illisible
│   └── messaging/                            files, écoute, traitement, messages déjà traités
└── src/test/java/com/goodfood/notification/  tests, avec un vrai RabbitMQ et un faux Mailjet
```

Les tests sont dans `src/test/java`, la place qu'attend Maven, et non dans un dossier `tests/`
([architecture §7](../../docs/architecture-technique.md#7-organisation-du-repository)).

Pour lire ce code sans connaître RabbitMQ ni Spring :

- **File** : la boîte aux lettres du service, `notification-service.events`. RabbitMQ y garde un message jusqu'à ce que le
  service dise qu'il l'a traité : c'est l'accusé de réception.
- **Échange et routing key** : Order et Delivery ne connaissent pas notre file. Ils envoient leurs messages à l'échange
  `goodfood.events`, avec une routing key (`order.placed`, `order.cancelled` ou `delivery.completed`), et RabbitMQ en met une
  copie dans chaque file liée à cette clé.
- **DLQ** (*dead letter queue*) : la file où le service met de côté un message qu'il n'arrive pas à traiter, pour qu'une
  personne le regarde.
- **`@Component`, `@Configuration`, `@Bean`** : Spring crée ces objets au démarrage et les branche lui-même. C'est pourquoi
  rien ne les appelle dans le code.
- **`@RabbitListener`** : Spring appelle cette méthode pour chaque message de la file. Si elle finit sans erreur, il envoie
  l'accusé de réception.
- **Template** : l'e-mail écrit d'avance, avec des trous. Thymeleaf les remplit là où il lit `th:text`, et rend inoffensif du
  HTML glissé dans un nom de plat.

## Ce que devient un message

| Ce qui arrive | Ce que fait le service | Compteur (`outcome`) |
|---|---|---|
| Message lisible et neuf | Envoie l'e-mail, puis retient son `eventId` | `applied` |
| `eventId` déjà traité | L'ignore | `already_done` |
| Mailjet saturé, en panne ou muet pendant 10 secondes, ou toute autre erreur | L'envoie dans `notification-service.events.retry`, qui le rend 5 secondes plus tard, 3 fois au plus | `retried` |
| Encore une erreur après ces 3 nouveaux essais | Le met dans la DLQ, `notification-service.events.dlq` | `dead_lettered` |
| Message illisible, champ manquant, type ou version inconnus | Le met tout de suite dans la DLQ : réessayer ne changerait rien | `dead_lettered` |
| Mailjet refuse la clé, l'adresse qui envoie ou le contenu, ou sa réponse est illisible | Pareil. Réponse illisible : l'e-mail est peut-être parti | `dead_lettered` |

Un message qui attend son nouvel essai ne bloque pas les suivants.

Trois limites :

- Un message peut donner deux envois à Mailjet : il n'a pas répondu à temps, alors que le premier e-mail était parti ; le
  service a redémarré, et il garde en mémoire seulement les `eventId` déjà traités ; ou on a rejoué le message à la main.
  C'est alors Mailjet qui doit refuser le second (limite DL-45 du livret, et « Envoyer de vrais e-mails » plus bas).
- La file est créée au premier démarrage du service. Un message publié avant est perdu pour lui. Ensuite, elle les garde
  tous, même quand il est arrêté.
- Supprimer `.retry` ou la DLQ pendant que le service tourne perd les messages qu'il y envoie ensuite : RabbitMQ confirme
  aussi une copie qu'aucune file ne reçoit. Arrêter le service avant ; il recrée ses files au démarrage.

Les noms et les messages lus sont décrits dans
[`notification-service.v1.yaml`](../../apis/asyncapi/notification-service.v1.yaml), et les règles communes à tous les
services dans [`apis/asyncapi`](../../apis/asyncapi/README.md).

## Configuration

Les variables sont dans [`env.example`](env.example), avec le rôle de chacune. Toutes ont une valeur par défaut, faite pour
un RabbitMQ lancé sur le poste, sauf celles de Mailjet, exigées seulement pour envoyer de vrais e-mails. Une valeur
impossible ou manquante arrête le démarrage, et la ligne `ERROR` du journal nomme la variable.

## Commandes

Il faut un [JDK 21](https://adoptium.net/temurin/releases/?version=21),
[Maven](https://maven.apache.org/install.html) 3.8.9 ou plus, qui télécharge le reste, et Docker démarré : les tests lancent
un vrai RabbitMQ, puis l'effacent. Depuis ce dossier, dans un terminal Bash (Git Bash sous Windows) :

```bash
# Tout vérifier, comme la CI : tests, couverture (target/site/jacoco/index.html) et SpotBugs, qui cherche les fautes probables
mvn verify

# Seulement la comparaison avec les contrats d'apis/, sans Docker
mvn test -Dtest=OrderEventContractTest

# Seulement les e-mails, sans Docker : les trois aperçus sont dans target/email-preview, à ouvrir dans un navigateur
mvn test -Dtest='Order*EmailTest'
```

### Lancer le service dans le cluster

Avec tous les autres services, depuis la racine du dépôt :

```bash
bash infra/minikube/deploy-goodfood.sh --build notification-service
```

Le guide de [`infra/minikube`](../../infra/minikube/README.md) dit comment préparer le cluster,
[envoyer de vrais e-mails](../../infra/minikube/README.md#envoyer-de-vrais-e-mails) et
[éteindre ce service](../../infra/minikube/README.md#éteindre-notification). Ses réglages sont dans
[son chart](../../infra/helm/charts/notification-service/values.yaml).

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

   Le journal du service montre un « E-mail simulé », puis un message « déjà traité ». Pour les deux autres e-mails, changer
   la routing key et l'exemple : `order.cancelled` avec `order-cancelled.v1.json`, ou `delivery.completed` avec
   `delivery-completed.v1.json`.

4. Lire les compteurs : un `applied`, et un `already_done` pour le doublon. Encore à zéro ? Le service a démarré avant
   RabbitMQ, et il réessaie toutes les 5 secondes : le message l'attend dans sa file.

   ```bash
   curl -s http://localhost:8081/actuator/prometheus | grep goodfood_messages
   ```

La page `http://localhost:15672` (compte `guest`, mot de passe `guest`) montre les files et leurs messages, onglet *Queues
and Streams*. À la fin, `docker stop notification-rabbitmq` arrête ce RabbitMQ et l'efface.

### Vérifier l'e-mail avec Mailpit

À faire quand un template change ; pour l'habillage commun, avec les trois e-mails.
[Mailpit](https://mailpit.axllent.org/) est une fausse boîte aux lettres : il montre l'e-mail et le compare à une table de ce
que chaque messagerie sait afficher. Il faut aussi `curl` et [`jq`](https://jqlang.org/download/).

1. Écrire les aperçus et démarrer Mailpit :

   ```bash
   mvn test -Dtest='Order*EmailTest'
   docker run -d --rm --name notification-mailpit -p 127.0.0.1:8025:8025 axllent/mailpit:v1.35.1
   ```

2. Lui donner un aperçu, avec son logo :

   ```bash
   email=order-received    # ou order-cancelled, ou order-delivered
   jq -n --arg email "$email" --rawfile html "target/email-preview/$email.html" --arg logo "$(base64 < target/email-preview/logo.png | tr -d '\n')" '{
       From: {Email: "envoi@goodfood.example", Name: "GoodFood"},
       To: [{Email: "demo@goodfood.example"}],
       Subject: $email,
       HTML: ($html | sub("src=\"logo.png\""; "src=\"cid:logo\"")),
       Attachments: [{Content: $logo, Filename: "logo.png", ContentType: "image/png", ContentID: "logo"}]
     }' | curl -s -H 'content-type: application/json' -d @- http://localhost:8025/api/v1/send
   ```

3. Le regarder sur `http://localhost:8025`, puis lister ce qu'au moins une messagerie n'affiche pas comme prévu :

   ```bash
   curl -s http://localhost:8025/api/v1/message/latest/html-check | jq -r '.Warnings[].Slug' | sort
   ```

À la fin, `docker stop notification-mailpit`. La liste attendue, dont les défauts sont acceptés, est dans la
[recherche](../../docs/recherches/html-emails.md) : regarder ce qui s'y ajoute. Cette table n'est pas un vrai affichage : il
reste à ouvrir l'e-mail dans de vraies boîtes.

### Envoyer de vrais e-mails

Il faut un compte Mailjet, avec une adresse qui envoie validée chez lui. La
[recherche](../../docs/recherches/mailjet-emails.md#offre-gratuite) dit où trouver ses clés, et combien d'e-mails un compte
neuf peut envoyer. Tous les e-mails arrivent à une seule adresse de démonstration, `MAILJET_DEMO_RECIPIENT`, quel que soit le
client (décision D-47 du livret). Dans le terminal du service, après l'étape 2 de « Lancer le service seul » et `Ctrl+C` :

```bash
# read -s : ce qui est tapé ne s'affiche pas. Les clés ne vont ni dans Git ni dans l'historique du terminal.
read -rsp 'Clé API : ' MAILJET_API_KEY; echo
read -rsp 'Clé secrète : ' MAILJET_API_SECRET; echo
read -rp 'Adresse qui envoie : ' MAILJET_SENDER
read -rp 'Adresse de démonstration : ' MAILJET_DEMO_RECIPIENT
export MAILJET_API_KEY MAILJET_API_SECRET MAILJET_SENDER MAILJET_DEMO_RECIPIENT
NOTIFICATION_PROVIDER=mailjet mvn spring-boot:run
```

Puis, dans l'autre terminal, publier l'exemple une fois (étape 3) : le journal dit « E-mail accepté par Mailjet », et
l'e-mail arrive, peut-être dans les indésirables.

> **À prouver au premier vrai envoi** : Mailjet refuse un second e-mail du même message. Sa documentation le promet, sans
> dire de délai, et personne ne l'a essayé. Pour le voir :
>
> 1. Une fois l'e-mail arrivé, arrêter le service avec `Ctrl+C` : il oublie les messages déjà traités.
> 2. Relancer la dernière ligne ci-dessus (les clés sont encore dans le terminal), puis publier le même exemple.
> 3. **Rien ne doit arriver**, même dans les indésirables. Le journal dira sans doute encore « E-mail accepté par Mailjet »,
>    et le compteur `applied`, remis à zéro par le redémarrage, passera à 1 : seule la boîte aux lettres fait foi.
>
> Si un second e-mail arrive, un client peut recevoir deux fois le même (limite DL-45 du livret).

Mailjet reconnaît un message à son `eventId`, mis dans `CustomCampaign` avec `DeduplicateCampaign`, et l'exemple garde
toujours le même. Pour recevoir un autre e-mail, lui en donner un nouveau :

```bash
sed "s/\"eventId\": \"......../\"eventId\": \"$(printf '%08x' $RANDOM)/" ../../apis/events/examples/order-placed.v1.json |
  docker exec -i notification-rabbitmq rabbitmqadmin publish message --exchange goodfood.events \
    --routing-key order.placed --payload-file -
```

### Ajouter un e-mail

Prendre pour modèle « commande annulée », sur le message `OrderCancelled` :

1. **Contrat** : ajouter le message à notre file dans
   [`notification-service.v1.yaml`](../../apis/asyncapi/notification-service.v1.yaml), puis sa routing key et son exemple dans
   `OrderEventContractTest`.
2. **Liaison** : relier sa routing key à notre file, dans `RabbitMqConfiguration`.
3. **Contenu du message** : comme `events/OrderCancelled`, avec seulement les champs que l'e-mail montre. Aucun champ montré,
   comme pour « commande livrée » : pas de classe à écrire.
4. **E-mail** : comme `email/content/OrderCancelledEmail`, un `@Component` qui suit `IOrderEmail`, avec son template et son
   test. Un template ne contient que son propre contenu : l'habillage est dans `email-layout.html`. Les lignes de tableau
   qu'il ajoute portent leur propre style : une couleur ou une police changée dans l'habillage se change aussi là.
5. **Essai avec un vrai RabbitMQ** : ajouter le message à `EVENTS_AND_THEIR_EMAIL`, dans `OrderEventListenerTest`.

L'envoi, les nouveaux essais et les compteurs ne changent pas. Une étape 1 ou 4 oubliée fait échouer
`every_message_of_our_contract_has_its_email`. L'étape 2 oubliée ne se voit que si les tests connaissent la routing key
(étapes 1 et 5) : sans elle, ils passent tous et le message n'arrive jamais.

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

2. **Réparer la cause.** La raison dit où chercher :
   - « Échec après 3 nouveaux essais » : le message est bon. La cause est dans le journal du service, aux lignes « Échec du
     traitement ».
   - « Mailjet a refusé l'e-mail » ou « Réponse de Mailjet illisible » : le message est bon. Suivre le tableau du journal, à
     la fin de ce README.
   - Une autre raison : c'est le message qu'il faut corriger, dans `/tmp/message.json`. Ici, y remettre `"eventVersion": 1`.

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

**Dans le cluster**, les étapes 1, 3 et 4 se font dans la
[console de RabbitMQ](../../infra/data/README.md#ouvrir-la-console-de-rabbitmq), onglet *Queues and Streams* :

- étape 1 : ouvrir la DLQ, `notification-service.events.dlq`, puis *Get messages* ;
- étape 3 : ouvrir `notification-service.events`, puis *Publish message*, avec le contenu du message dans *Payload* ;
- étape 4 : dans la DLQ, *Get messages* encore, avec *Ack Mode* sur *Automatic ack*.

Seul le contenu repart, sans ses en-têtes : avec `x-retry-count`, le message n'aurait plus droit qu'à un seul essai. Il va
dans notre file, et non dans `goodfood.events`, que d'autres services écoutent aussi.

Le même message peut être deux fois dans la DLQ, si RabbitMQ a confirmé la première copie trop tard. Le rejouer une fois
suffit, puis retirer les deux.

Si l'e-mail de ce message était déjà parti, Mailjet doit refuser le second, ce qui reste à prouver (« Envoyer de vrais
e-mails »). Il refuserait sans doute aussi de renvoyer un e-mail que la messagerie du client a rejeté.

### Changer l'attente avant un nouvel essai

RabbitMQ ne change pas les réglages d'une file qui existe déjà. Changer `NOTIFICATION_RETRY_DELAY` demande donc trois étapes :

1. Arrêter le service : pendant que la file manque, un message en échec serait perdu.
2. Supprimer la file `.retry`. RabbitMQ refuse tant qu'un message y attend : il en sort seul, une fois son délai passé.

   ```bash
   docker exec notification-rabbitmq rabbitmqctl delete_queue notification-service.events.retry --if-empty
   ```

3. Relancer le service avec la nouvelle valeur : il recrée la file.

Sans la deuxième étape, le service marche mais garde l'ancien délai. Seules des lignes `PRECONDITION_FAILED` le montrent.

**Dans le cluster**, les mêmes étapes, depuis la racine du dépôt (`<profil>` et `<namespace>` : dans
[`cluster-settings.sh`](../../infra/minikube/cluster-settings.sh)) :

```bash
bash infra/minikube/deploy-goodfood.sh --set notification-service.enabled=false
minikube kubectl -p <profil> -- --context <profil> -n <namespace> exec rabbitmq-0 -- \
  rabbitmqctl delete_queue notification-service.events.retry --if-empty
bash infra/minikube/deploy-goodfood.sh --set notification-service.rabbitmq.retryDelay=10s
```

Avec de vrais e-mails, ajouter à la dernière commande `--set notification-service.email.provider=mailjet` : sinon, le
simulateur traite les commandes passées entre-temps, et leurs e-mails ne partent pas.

Changer aussi la valeur dans [son chart](../../infra/helm/charts/notification-service/values.yaml), sinon le lancement
suivant redemande l'ancienne attente, que RabbitMQ refuse. Revenir en arrière demande les mêmes étapes.

## Savoir si le service va bien

Sur le port 8081 :

| Adresse | Ce qu'elle dit |
|---|---|
| `/actuator/health/readiness` | `UP` quand le service est connecté à RabbitMQ |
| `/actuator/health/liveness` | `UP` tant qu'il écoute sa file ou réessaie de joindre RabbitMQ. `DOWN` : l'écoute s'est arrêtée pour de bon, Kubernetes doit le relancer |
| `/actuator/prometheus` | Les métriques, dont `goodfood_messages_handled_total`, par type de message et par issue |

Mailjet en panne ne change pas l'état de santé : relancer le service n'y ferait rien. Ce sont les compteurs `retried` et
`dead_lettered` qui le montrent.

Le journal est en JSON, une ligne par événement. Les lignes écrites pendant le traitement d'un message portent son `eventId`,
son `orderId` et son `correlationId` : chercher la valeur du `correlationId` pour suivre une commande d'un service à l'autre.
Un message refusé dès la lecture (illisible, incomplet ou d'une version inconnue) n'a pas ces champs : le chercher dans la
DLQ. Le journal ne montre ni le client, ni une adresse, ni le contenu du message, ni une clé.

| Dans le journal | Cause | Que faire |
|---|---|---|
| `Connection refused` | RabbitMQ est arrêté, ou l'adresse est fausse | Le démarrer, ou corriger `SPRING_RABBITMQ_ADDRESSES`. Le service attend RabbitMQ et repart seul |
| `ACCESS_REFUSED`, et le service s'arrête | RabbitMQ refuse le compte : arrêt en quelques secondes. Ou il manque au compte un droit pour créer les files : le service n'est jamais prêt, et s'arrête après une minute et demie | Corriger le compte dans `SPRING_RABBITMQ_ADDRESSES`, ou ses droits. La ligne nomme la file ou l'échange refusé |
| `ACCESS_REFUSED`, et le service a l'air sain | Un droit a été retiré après la création des files : des messages ne passent plus. Si c'est celui d'écrire dans `goodfood.dlx`, RabbitMQ redonne sans arrêt au service le message à mettre de côté : rien n'est perdu, mais le journal se remplit très vite et un cœur est occupé | Rendre le droit : la ligne nomme la file ou l'échange refusé. Si le journal dit seulement `Channel closed by application`, chercher la ligne `ACCESS_REFUSED` |
| `PRECONDITION_FAILED` | Une file ou un échange existe déjà, avec d'autres réglages | Pour `.retry`, suivre « Changer l'attente avant un nouvel essai ». Pour un échange, comparer avec les autres services : ils doivent tous le déclarer pareil |
| `Message mis en DLQ` | La raison est à la fin de la ligne | Suivre « Lire un message mis de côté, puis le rejouer » |
| `Mailjet n'a pas confirmé l'e-mail` | Mailjet est saturé (`MailjetRateLimitException`), en panne (`MailjetServerException`), ou injoignable, coupé ou muet pendant 10 secondes (`MailjetClientCommunicationException`) | Rien : le service réessaie seul. Après 3 nouveaux essais, le message attend dans la DLQ |
| `Mailjet a refusé l'e-mail` | `HTTP 401` : clé fausse ou suspendue. `HTTP 403` ou `send-0008` : adresse qui envoie pas validée chez Mailjet. `mj-0013` : adresse mal écrite. Les autres codes sont dans [sa documentation](https://dev.mailjet.com/docs/email-api/send-api-v31/send-api-errors) | Corriger la variable `MAILJET_…`, relancer le service, puis rejouer le message |
| `Réponse de Mailjet illisible` | Mailjet a répondu, sans dire clairement s'il a pris l'e-mail | Regarder si l'e-mail est arrivé avant de rejouer le message |
