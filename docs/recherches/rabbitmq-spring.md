# RabbitMQ depuis Spring Boot (Notification Service)

## Question

22/12/2026, GF-61 à GF-63 : quelles versions, et comment un consommateur Spring
Boot suit-il la convention des messages déjà écrite pour Order Service
(topologie, reprises, DLQ, idempotence, contrat, métriques, tests) ?

La convention est dans `apis/asyncapi/README.md`. Elle est décidée depuis le
23/12/2026 (D-19 du [livret Scrum](../livret-scrum.md), GF-70, PR #49, pas encore
fusionnée ce jour-là). Les essais datent de la veille : ils ont utilisé
l'ancien nom de notre file, `notification-service.order-placed`. Le 23/12, le
service a été écrit (GF-61) : ses tests passent avec le nouveau nom,
`notification-service.events`, et ce qu'il a montré en plus est daté du 23/12.

## Réponse

Le code écrit depuis est dans
[`services/notification-service`](../../services/notification-service/README.md).
Plus bas, un passage qu'il montre déjà donne seulement le nom de la classe ou du
fichier.

### Versions au 22/12/2026

| Élément | Version | D'où |
|---|---|---|
| Spring Boot | 4.2.1 (support libre jusqu'au 31/12/2027) | Maven Central, API `api.spring.io` |
| Spring AMQP (`spring-rabbit`) | 4.2.1 | BOM de Boot 4.2.1 |
| Client `amqp-client` | 5.37.1 (géré par Boot ; 5.39.0 existe) | BOM, `dependency:tree` |
| Jackson | 3.1.9 (`tools.jackson`) | BOM |
| Testcontainers | 2.0.5 | BOM |
| Awaitility | 4.3.0 | BOM |
| RabbitMQ | image `rabbitmq:4-management-alpine`, celle des tests d'Order ; 4.4.2 le 22/12 | `MessagingTests.cs`, `docker image inspect` |

- Boot 4.0 reste libre jusqu'au 31/12/2026 seulement : ne pas le prendre.
- **Piège** : en 4.2, le starter RabbitMQ s'appelle
  `spring-boot-starter-rabbitmq` (tests : `spring-boot-starter-rabbitmq-test`).
  `spring-boot-starter-amqp`, le nom de Boot 4.0 et 4.1, désigne maintenant
  AMQP 1.0 : avec lui, `@RabbitListener` et `RabbitTemplate` ne compilent pas
  (essayé).
- Convertisseur JSON : `JacksonJsonMessageConverter` (Jackson 3).
  `Jackson2JsonMessageConverter` est celui de Jackson 2. Pour ce service, aucun
  convertisseur n'est nécessaire : recevoir le `Message` brut et le lire avec un
  `JsonMapper` réglé pour refuser un champ absent ou nul, ce qu'il ne fait pas par
  défaut. Un corps illisible arrive alors dans notre code, qui le met en DLQ avec
  `x-error`.
- Spring convertit quand même le corps avant d'appeler la méthode. Un message
  annoncé `application/x-java-serialized-object`, ou `text/plain` dans un encodage
  inconnu, échoue là : il part en DLQ par le réglage de la file, sans `x-error` ni
  compteur (essayé le 23/12). Un message conforme (`application/json`) n'est pas
  concerné.

### La convention, vérifiée à la source

Conforme : échanges `goodfood.events` (`topic`), `goodfood.commands` (`direct`),
`goodfood.dlx` (`direct`) ; files `<file>.retry` (TTL 5 s, retour par l'échange
par défaut) et `<file>.dlq` (liée à `goodfood.dlx` par son propre nom) ;
en-têtes `x-retry-count` et `x-error` ; 3 nouveaux essais (donc 4 livraisons)
puis DLQ ; non traitable en DLQ tout de suite ; ports 8080 et 8081.

Précisions et écarts :

- Notre file s'appelle `notification-service.events` : la règle donne à chaque
  service une seule file pour tous les événements qu'il écoute. Un événement de
  plus est une liaison de plus vers elle. La clé de routage de la commande créée
  est `order.placed`.
- La file principale porte aussi `x-dead-letter-exchange=goodfood.dlx` et
  `x-dead-letter-routing-key=<file>.dlq` (`RabbitMqTopology.cs`).
- **Chemins HTTP différents** : Order expose `/metrics` sur 8081 et ses sondes
  `/health/live` et `/health/ready` sur 8080. Actuator donne par défaut
  `/actuator/prometheus` et `/actuator/health/liveness|readiness`. Le chart de
  Notification doit donner ses propres chemins (voir « Métriques »).
- Notification n'a pas de commande à recevoir : `goodfood.commands` ne le
  concerne pas.

### Topologie

Le code et les noms : `RabbitMqConfiguration`, essayé contre un vrai broker.

- Les échanges partagés doivent avoir les mêmes réglages qu'Order (type, durables,
  pas d'auto-suppression), sinon le broker refuse la déclaration
  (`406 PRECONDITION_FAILED`, essayé). La suite dépend du moment : voir
  « Démarrage, refus et arrêt ».
- **Changer le délai (TTL) d'une file `.retry` existante ne se voit presque
  pas** : le broker refuse, mais l'application démarre, reste prête et consomme
  (essayé). L'ancien délai reste en place, et la file principale n'est lue
  qu'après 18 s de déclarations refusées (essayé le 23/12). Arrêter Notification,
  supprimer la file (`rabbitmqctl delete_queue <file> --if-empty`, qui refuse
  tant qu'elle contient un message), puis relancer.
- **Une file supprimée pendant que le service tourne perd ses messages sans rien
  dire** : le broker confirme aussi une copie qu'aucune file ne reçoit (essayé le
  23/12 avec la DLQ). Order fait pareil (`mandatory: false`).
- **Un `OrderPlaced` publié avant que la file existe est perdu** : un échange
  `topic` sans file liée jette le message (`routed: false`, essayé), et Order
  publie avec `mandatory: false` (`OutboxPublisher.cs`). Dans la démonstration,
  démarrer Notification avant la première commande.

### Démarrage, refus et arrêt

Essayé le 22/12 sur un poste, ou le 23/12 quand la ligne le dit, avec un broker
neuf à chaque fois, sauf quand nos files existent déjà. « Prêt » : la
disponibilité inclut la connexion à RabbitMQ (groupe `readiness` =
`readinessState,rabbit`).

| Situation | Sonde de vie | Prêt | Ce qui se passe |
|---|---|---|---|
| Démarrage normal (5 fois) | 200 | oui | les trois files existent dès que le pod est prêt |
| RabbitMQ absent, puis là | 200 | non, puis oui | rien à faire : files créées, message traité. L'écoute réessaie toutes les 5 s : elle peut commencer 5 s après « prêt » (revu le 23/12) |
| RabbitMQ coupé, puis relancé | 200 | non, puis oui | le message attend dans la file ; l'écoute reprend quelques secondes après « prêt » |
| Mot de passe refusé | pas relevé | non | l'application sort avec le code 1 après 7 s (essayé le 23/12) |
| Droit d'écrire dans `goodfood.dlx` absent, sans nos files | 503 | non | aucune file ; le démarrage échoue après 34 s, puis l'application sort avec le code 1 après 94 s : avec `correlated`, Spring garde ses fils de confirmation 60 s (essayé le 23/12) |
| Échange déclaré autrement, RabbitMQ déjà là, sans nos files | 503 | non | l'application sort avec le code 1, en 30 à 45 s (mesuré avant `correlated` ; sans doute une minute de plus depuis, comme à la ligne d'avant) |
| Même refus, mais nos files existent déjà | 200 | oui | l'application démarre en 18 à 23 s et lit sa file ; des lignes `PRECONDITION_FAILED` nomment l'échange. Pareil si RabbitMQ arrive après elle (essayé le 25/12 dans le cluster, `goodfood.dlx` en `fanout`) |
| Même refus, sans nos files, et RabbitMQ arrive **après** l'application | 200 | **oui** | l'écoute s'arrête pour de bon, aucune file : chaque message est perdu, même une fois le conflit corrigé |

La dernière ligne est le piège : la santé RabbitMQ de Boot ne regarde que la
connexion. Une petite classe suffit pour le voir, `ListenerHealthIndicator`.

- À mettre dans la sonde de **vie** (groupe `liveness` d'`application.yaml`) :
  seul un redémarrage relance l'écoute. À l'essai, la vie passe à 503 après 35 s ;
  relancée, l'application sort avec le code 1 tant que le conflit est là, puis
  repart normalement une fois qu'il est corrigé. Un RabbitMQ simplement absent
  (40 s) ne la fait pas échouer.
- Dans la disponibilité seule, le pod devient « non prêt », mais ne repart pas.
- Sans aucune classe : `spring.rabbitmq.listener.simple.missing-queues-fatal:
  false`. L'application réessaie sans fin et repart seule dans les 30 s qui
  suivent la correction (essayé). Mais elle reste « prête » pendant tout le
  conflit : rien ne le montre, sauf les logs.

**Arrêt pendant un envoi.** Spring attend 5 s la fin du message en cours, puis
coupe : avec un envoi de 8 s, le message revient et le client reçoit **deux
e-mails** (essayé). Avec 20 s, un seul, même si trois messages attendent : Spring
rend à la file ceux qu'il n'a pas commencés. Le réglage est dans
`RabbitMqConfiguration#shutdownTimeout`.

20 s dépasse un appel à Mailjet (10 s) plus la confirmation d'une copie (5 s), et
reste sous les 30 s que laissent par défaut Kubernetes (page *Pod Lifecycle*) et
Boot (`spring.lifecycle.timeout-per-shutdown-phase`). Un pod tué net peut
toujours envoyer deux fois.

### Accusé de réception et reprises

| Ce qui existe tout fait | Colle à la convention ? |
|---|---|
| Intercepteur de reprise (`RetryInterceptorBuilder`) | Non : essais dans le processus, sans file `.retry` ni `x-retry-count` |
| `RepublishMessageRecoverer` | En partie : ajoute `x-exception-message`, `x-exception-stacktrace`, `x-original-exchange`, `x-original-routingKey`, pas `x-error` ; ne fait qu'après les essais locaux. Variante avec confirmations : `RepublishMessageRecovererWithConfirms` |
| `x-death` (posé par le broker) | Non : la convention compte dans `x-retry-count` |
| `MessageProperties.getRetryCount()` | Non : en-tête `retry-count`, lié à `x-death` |

Le plus court : une méthode `@RabbitListener` qui reproduit
`OrderCommandConsumer` à la main, `OrderEventListener`. Elle attend la
confirmation de chaque copie, avec `publisher-confirm-type: correlated`
(`application.yaml`). `prefetch` y vaut 10, comme pour Order (250 par défaut).

**Piège** : avec `simple` et `waitForConfirmsOrDie`, un message peut se perdre.
Quand RabbitMQ refuse la copie (échange supprimé, droit manquant), il ferme le
canal. S'il le ferme avant le début de l'attente, Spring donne à l'attente un
canal neuf, qui n'a rien à confirmer : elle réussit, et le message est acquitté
sans copie
([`CachingConnectionFactory`](https://github.com/spring-projects/spring-amqp/blob/v4.2.1/spring-rabbit/src/main/java/org/springframework/amqp/rabbit/connection/CachingConnectionFactory.java),
`CachedChannelInvocationHandler#invoke`). Essayé le 23/12, échange supprimé et un
seul cœur : un message perdu en 1 à 3 s. Avec `correlated`, chaque copie a sa
propre réponse (`CorrelationData`), et un canal fermé vaut un refus.

**Piège** : un message reçu ne garde pas son mode persistant. Republié sans
`setDeliveryMode`, il part dans `.retry` ou `.dlq` comme un message temporaire :
RabbitMQ redémarre, et les deux copies ont disparu (essayé ; avec la ligne,
elles sont là).

- Accusé **automatique** (`AUTO`, le défaut) : le conteneur acquitte quand la
  méthode rend la main. Comme la méthode ne rend la main qu'après la
  confirmation de la copie, en `correlated` (piège plus haut), on a la même
  garantie que l'accusé manuel d'Order, avec moins de code. Si la publication
  échoue, l'exception remet le message dans la file
  (`defaultRequeueRejected=true`), sans délai.
- Essai du 22/12 : un message toujours en échec arrive en DLQ avec
  `x-retry-count=3` et `x-error`, après 4 livraisons ; un message « poison » y
  va tout de suite.
- Après un passage par `.retry`, le message porte un en-tête `x-death`.
  `ConditionalRejectingErrorHandler` **jette en l'acquittant** un message qui a
  `x-death` et provoque une exception jugée fatale (conversion, mauvaise
  signature de méthode). Recevoir le `Message` brut et attraper les erreurs dans
  la méthode évite ce cas.

### Idempotence par `eventId`

Order garde les `eventId` dans PostgreSQL (« inbox »), dans la même transaction
que le changement de statut : l'effet et la marque sont indissociables. Un
e-mail est un effet extérieur : aucune transaction ne peut le lier à une marque.
Mailjet n'a pas de clé d'idempotence, seulement une protection par campagne
([recherche](mailjet-emails.md)).

| Ordre | Le service tombe entre les deux | Résultat |
|---|---|---|
| Envoyer, puis marquer, puis acquitter | après l'envoi, avant la marque | message relivré, **deux e-mails** |
| Envoyer, puis marquer, puis acquitter | après la marque, avant l'accusé | relivré ; une marque durable l'ignore, une marque en mémoire a disparu |
| Marquer, puis envoyer, puis acquitter | après la marque, avant l'envoi | relivré et ignoré, **e-mail perdu** |

| Où est la marque | Protège | Ne protège pas |
|---|---|---|
| Mémoire (ensemble borné) | doublon publié par l'outbox d'Order (même `eventId`), message rejoué à la main, tant que le pod vit | redémarrage, deux pods |
| PostgreSQL, clé primaire `event_id` | en plus : redémarrage et plusieurs pods | la panne entre l'envoi et la marque ; coûte une base, son compte, son Secret |

Exemple : Order tombe après la confirmation du broker mais avant son commit, et
republie `OrderPlaced`. Les deux marques l'ignorent. Si Notification a redémarré
entre les deux copies, seule la marque en base l'ignore.

Dans les deux cas : marquer **après** un envoi réussi (un e-mail en double gêne
moins qu'un e-mail perdu), ne jamais marquer un échec. APP-1 de la
[stratégie de tests](../test-strategy.md) vérifie que « le même message rejoué
N fois » ne donne qu'un effet : les deux marques passent ce test.

**Recommandation** : la mémoire, derrière une petite interface, un seul pod, et
la limite écrite dans le livret. La base se justifie si Notification doit avoir
plusieurs pods.

### Validation contre le schéma JSON

- Order valide les schémas **dans les tests seulement** (`EventContractTests.cs`)
  et contrôle à la main à l'exécution (`MessageEnvelope.TryParse`). Faire
  pareil. À l'exécution : enveloppe complète, `eventType`, `eventVersion == 1`,
  champs du `payload` utilisés ; sinon DLQ.
- Les schémas sont en JSON Schema 2020-12. Leur `$id` est une URL
  (`https://goodfood.example/events/<fichier>`), jamais téléchargée, et un schéma
  cite son voisin par son nom de fichier.
  `com.networknt:json-schema-validator` 3.0.9 (Jackson 3) les valide, en portée
  `test`, sans réseau : il demande `order-placed`, `envelope` et `address` par leur
  URL (essayé le 23/12). Le code : `OrderEventContractTest#orderPlacedSchema`. Sans
  `formatAssertionsEnabled`, une date invalide passe.
- Les tests lisent `apis/events/` à la racine du dépôt. Le contexte de l'image
  est le dossier du service : construire l'image sans les tests.

### Métriques, logs, sondes

- `spring-boot-starter-actuator` + `micrometer-registry-prometheus`.

```yaml
management:
  server.port: 8081
  endpoints.web.exposure.include: health,prometheus
  endpoint.health.probes.add-additional-paths: true   # /livez et /readyz sur 8080
logging.structured.format.console: ecs              # JSON ; le contenu du MDC y est
```

- Déjà fournis (vus à l'essai) : `rabbitmq_consumed_total`,
  `rabbitmq_published_total`, `rabbitmq_rejected_total`,
  `spring_rabbitmq_listener_seconds`.
- À ajouter, avec les mêmes noms qu'Order : compteur
  `goodfood.messages.handled` (étiquettes `event_type`, `outcome` :
  `applied`, `already_done`, `retried`, `dead_lettered`), qui devient
  `goodfood_messages_handled_total` ; et un compteur d'e-mails par issue.
  `event_type` vient du message : le borner aux types connus.
- `correlationId` : le poser dans le MDC (`MDC.putCloseable`) avec `eventId` et
  `orderId` au début du traitement ; le borner comme `CorrelationIds.cs`. Ne pas
  écrire l'adresse e-mail dans les logs.
- Compteurs créés à 0 dès le démarrage (essayé) : sans ça, une alerte ne voit
  pas passer le premier message en DLQ, car la série n'existait pas (mémoire du
  modèle).
- Sondes : `/livez` et `/readyz` sur 8080 (la doc de Boot conseille de sonder le
  port principal quand la gestion est à part), métriques sur
  `/actuator/prometheus` en 8081. La disponibilité n'inclut pas RabbitMQ par
  défaut ; `/actuator/health` l'inclut : ne pas le donner à une sonde. Un service
  sans API peut n'ouvrir que 8081 (essayé) : deux ports lancent deux serveurs.

### Raccordement (GF-63)

- Suivre le chart d'Order : Secret `notification-rabbitmq`, clé `uri`
  (`amqp://…@rabbitmq:5672/`), passé en `SPRING_RABBITMQ_ADDRESSES`. Boot y lit
  l'hôte, l'utilisateur, le mot de passe et le vhost (`RabbitUri.java`, essayé).
- **Mot de passe en lettres et chiffres seulement.** Un `@` écrit tel quel dans
  l'adresse coupe le mot de passe en deux : l'application ne se connecte pas et
  écrit la fin du mot de passe dans ses logs (74 fois à l'essai). Encodé en
  `%40`, il passe.
- **Sur un poste, `127.0.0.1` et non `localhost`.** `localhost` a deux adresses
  (`127.0.0.1` et `::1`) : le client essaie l'une puis l'autre, et ne garde que la
  dernière erreur (`ConnectionFactory.java`, l.1395-1416). Un mot de passe refusé
  s'affiche alors `Connection refused`, et l'application attend sans fin. Avec une
  seule adresse, elle s'arrête en disant `ACCESS_REFUSED` (essayé le 23/12).
- Le chart des bases (GF-65) crée le compte et ce Secret, depuis l'entrée
  `notification-service` d'`infra/data/values.yaml`.

**Droits du compte RabbitMQ**, trouvés en les retirant un par un. Avec ces trois
expressions, le premier démarrage et les suivants passent sans refus (essayé avec
l'ancien nom de la file, puis dans le cluster avec le nouveau) :

```
configure ^(goodfood\.(events|dlx)|notification-service\.events(\.retry|\.dlq)?)$
write     ^(amq\.default|goodfood\.dlx|notification-service\.events(\.dlq)?)$
read      ^(goodfood\.(events|dlx)|notification-service\.events(\.retry)?)$
```

- Un droit manquant se voit à une ligne `ACCESS_REFUSED` dans les logs.
  L'application reste debout, et dans quatre cas elle reste même « prête » sans
  marcher (rien n'est lu, ou rien n'arrive en DLQ).
- **Limite** : écrire dans `amq.default` permet de publier dans la file de
  n'importe quel service (essayé vers `order-service.commands`). La convention le
  demande, car `.retry` revient par l'échange par défaut ; GF-70 l'a gardée telle
  quelle.

**Mémoire** (essai sous 384 Mio et 0,5 CPU, tas limité à 35 %) : 158 à 175 Mio au
repos, 193 Mio au plus après deux rafales de 200 messages, 136 Mio de tas, aucun
arrêt forcé ; prêt 8 s après le lancement. Demander 256 Mio et limiter à 384
laisse de la marge. Le prototype ne gardait pas les `eventId` et personne ne
lisait ses métriques. Le vrai service, dans le cluster avec les mêmes limites :
180 à 235 Mio au plus après quelques messages, environ 150 Mio au repos, prêt en
8 à 9 s.

### Essais dans le cluster (25/12/2026)

Sur un cluster Minikube jetable, avec le script de l'équipe et tous les services
construits depuis la branche :

- **Une vraie commande** passée par la gateway arrive à Notification : e-mail
  simulé, et dans son journal le `correlationId` donné à la gateway.
- **Un compte RabbitMQ de plus** fait redémarrer RabbitMQ : le message en attente
  dans la DLQ y est toujours.
- **Mailjet injoignable** (une règle réseau bloque la sortie) : 3 nouveaux essais,
  puis la DLQ. Le pod reste prêt et ne redémarre pas.
- **Éteinte** par `notification-service.enabled=false` : les autres pods ne
  bougent pas, une commande passe, son message attend. Rallumée, elle le traite.
- **Écoute arrêtée pour de bon** (dernière ligne du tableau des démarrages) :
  Kubernetes relance le conteneur 58 s après la commande qui rallume RabbitMQ
  (un seul passage). Le conflit corrigé, il lit de nouveau sa file.

### Tests

- Le modèle : `OrderEventListenerTest`, avec un vrai RabbitMQ dans un conteneur, et
  Awaitility pour attendre sans pause fixe.
- Dépendances de test : `spring-boot-testcontainers`,
  `org.testcontainers:testcontainers-rabbitmq` et
  `testcontainers-junit-jupiter` (noms de Testcontainers 2),
  `spring-boot-starter-rabbitmq-test`, `awaitility`.
- Raccourcir le délai de reprise par propriété (200 ms à l'essai).
- Date écrite par .NET : `2026-12-22T19:30:15.1234567+00:00` passe le schéma et se
  lit en `Instant` (essayé avec Jackson 3). C'est la forme attendue d'après le
  code d'Order ; un vrai message d'Order a été lu dans le cluster le 25/12.
- CI : `detect-modules.sh` reconnaît un `pom.xml`, puis `ci.yml` lance
  `mvn -B verify` en JDK 21. Les runners `ubuntu-latest` ont Docker : les 125
  tests d'Order, qui lancent aussi des conteneurs, y passent
  ([preuves](../schemas/tests-in-pipeline.md#preuves-dans-le-dépôt)).
- Lire la DLQ à la main : l'API de gestion
  (`POST /api/queues/%2F/<file>/get`) répond `415` sans l'en-tête
  `content-type: application/json`, que `curl -d` n'envoie pas (essayé le 23/12).
  La marche à suivre est dans le
  [README du service](../../services/notification-service/README.md).
- Durée : 21 s pour 4 tests sur un poste, image RabbitMQ à télécharger comprise,
  dépendances Maven déjà là ; 13 s pour la classe avec le broker.

## Sources

- Essais jetables du 22/12/2026 (hors dépôt) : Boot 4.2.1, JDK 21, Maven,
  `rabbitmq:4.4-management` ; topologie, reprises, DLQ, sondes, métriques,
  validation de schéma, puis démarrages, refus, droits, adresse, arrêt et mémoire.
- Service lancé sur un poste et ses tests, le 23/12/2026 (GF-61), avec la même
  image (RabbitMQ 4.4.2), puis dans un cluster Minikube jetable le 25/12 (GF-63).
- Code d'`amqp-client` 5.37.1, archive des sources sur Maven Central.
- Maven Central (`maven-metadata.xml`, BOM `spring-boot-dependencies` 4.2.1,
  POM des starters 4.0.11, 4.1.4, 4.2.1) et
  <https://api.spring.io/projects/spring-boot/generations>, lus le 22/12/2026.
- Code de Spring AMQP, étiquette `v4.2.1` :
  `RepublishMessageRecoverer`, `ConditionalRejectingErrorHandler`,
  `MessageProperties`, `AbstractMessageListenerContainer`,
  `CachingConnectionFactory`, `PublisherCallbackChannelImpl`
  (<https://github.com/spring-projects/spring-amqp/tree/v4.2.1>).
- Code de Spring Boot `v4.2.1` : `RabbitUri`, `RabbitProperties`, doc
  `features/logging.adoc` ; doc Actuator via Context7
  (`/spring-projects/spring-boot`, branche courante, pas propre à 4.2).
- Délai d'arrêt d'un pod (30 s) : page *Pod Lifecycle* de Kubernetes 1.37,
  <https://kubernetes.io/docs/concepts/workloads/pods/pod-lifecycle/>.
- networknt, via Context7 (`/networknt/json-schema-validator`).
- Branches des PR non fusionnées : `apis/`, `services/order-service/`,
  `infra/helm/charts/order-service/` et la note
  `docs/recherches/rabbitmq-dotnet.md`.

## Limites

- Non essayé : un vrai envoi par Mailjet depuis le cluster.
- Quorum queues non évaluées (Order utilise des files classiques).

## Pourra resservir pour

GF-61, GF-62, GF-63, GF-70, GF-81 (démonstration de la redelivery), la Saga si
elle est écrite en Spring.
