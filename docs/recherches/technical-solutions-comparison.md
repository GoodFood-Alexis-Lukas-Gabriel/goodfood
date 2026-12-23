# Quelles deux solutions techniques comparer

Une note est une proposition, pas une décision (voir `README.md`). RabbitMQ et Kafka ont été retenus le 22/12/2026 : D-32 du [livret Scrum](../livret-scrum.md). L'essai est écrit depuis le 23/12/2026 : ses commandes, ses résultats et sa conclusion sont dans son [README](../../tests/comparisons/broker/README.md), et ce qu'il a changé à cette note est sous [Retenu le 23/12/2026](#retenu-le-23122026).

## Question

Le 22/12/2026, pour GF-95. Quelle paire de solutions techniques expérimenter et comparer, et avec quel protocole, pour un rendu le 08/01/2027 ?

Ce qui est demandé :

- Grille (critère du bloc « Maintenir et développer son expertise », 3 points) : « 2 solutions techniques permettant de mettre en œuvre l'application à développer sont expérimentées. Leur démonstration met en avant les avantages et inconvénients de chacune d'elles ».
- Consignes §2 : « Les avantages, inconvénients et limitations de chacune des 2 solutions doivent être clairement présentés. Vous réalisez une démonstration comparative ». Exemples cités : Keycloak/Auth0, Kind/Minikube/OpenShift Local, Spring Boot/Quarkus/ASP.NET Core, RabbitMQ/Kafka.

La comparaison des deux CI/CD est un autre critère, traité ailleurs.

## Réponse

**Proposition : RabbitMQ contre Kafka**, sur les messages de la Saga, avec un même consommateur Spring Boot pour les deux.

1. **Elle répond à la question la plus probable sur notre architecture** : « pourquoi un broker de files pour une Saga ? ». Elle porte sur la fiabilité, attribut de priorité 1 ([stratégie de tests](../test-strategy.md), §2 ; risque APP-3, commande perdue ou bloquée dans la Saga).
2. **Peu de choses changent** : le broker, et avec lui la façon d'attendre entre deux essais. Même auteur, même langage, même message, même traitement. La comparaison est difficile à truquer.
3. **La démonstration montre des comportements** (un message reste ou disparaît, un consommateur travaille ou attend), pas des écarts de millisecondes. Elle résiste à un poste chargé et ne demande ni compte, ni Internet, ni le cluster.

Ce que ce choix coûte : Kafka n'est pas dans le POC. Il faut l'apprendre assez pour répondre aux questions.

La comparaison **justifie** un choix déjà écrit (`.claude/rules/poc-rules.md` : « RabbitMQ transporte les commandes et les événements de la Saga »). Elle ne le rouvre pas.

**Second choix : Spring Boot contre ASP.NET Core**, si l'équipe veut que la mesure aide à choisir la stack de la Saga, encore à décider le 22/12 (ASP.NET Core depuis le 23/12 : D-01). Elle n'y aide que si elle est faite avant d'écrire la Saga.

### Les paires en bref

| Paire | Ce qu'elle apprend sur notre application | Déjà là | À ajouter | Risque principal | Avis |
|---|---|---|---|---|---|
| RabbitMQ / Kafka | Que deviennent les messages de la Saga en cas de panne, d'erreur, de montée en charge | RabbitMQ, contrats, consommateur Spring à écrire | Kafka en conteneur, une variante du consommateur | Comparer deux usages différents de façon injuste | **Retenue** |
| Spring Boot / ASP.NET Core | Ce que coûte chaque stack au démarrage et en mémoire, pour le HPA et la Saga | Les deux stacks | Le même consommateur dans la seconde stack | Des chiffres qui dépendent surtout des réglages | Second choix |
| Minikube / Kind | Quel cluster local pour l'équipe et la CD | Minikube, script de démarrage | Kind et ses addons, un second cluster | Mémoire du poste ; peu de lien avec l'application | Possible, faible |
| Keycloak / Auth0 | Héberger l'identité ou la louer | Keycloak (à configurer) | Compte Auth0, autre lecture des rôles | Service en ligne le jour J | Écartée |
| Django / ASP.NET Core, PostgreSQL / MongoDB, REST / événements | Voir plus bas | Partiellement | Beaucoup | Pas de « même travail » | Écartées |

### RabbitMQ contre Kafka

**Question de l'intervenant** : « Pourquoi RabbitMQ et pas Kafka ? Que se passe-t-il si le service de paiement tombe ? »

**Déjà là** (branches en attente de fusion, PR #31 à #37) :

- contrats : `apis/asyncapi/order-service.v1.yaml`, `apis/events/order-placed.v1.schema.json`, `apis/events/examples/order-placed.v1.json` ;
- côté RabbitMQ, dans `services/order-service/src/OrderService/Messaging/` : outbox, confirmations du broker, file `.retry` avec délai, file `.dlq`, idempotence.

Le consommateur Spring Boot (Notification, ticket GF-61) est à écrire de toute façon.

**Versions** (lues le 22/12/2026) : RabbitMQ 4.4.2, Kafka 4.4.0, Spring Boot 4.2.1 (Java 17 à 27).

| | RabbitMQ (file) | Kafka (groupe de consommateurs) |
|---|---|---|
| Après lecture | Le message confirmé est retiré | Le message reste, 7 jours par défaut, réglable (`retention.ms`) ; chaque groupe garde sa position |
| Rejouer le passé | Non avec une file ; oui avec un *stream* RabbitMQ | Oui, tant que le message est gardé |
| Ordre | Peut se perdre avec des retries ou plusieurs consommateurs (vu le 23/12/2026 avec quatre lecteurs) | Garanti dans une partition |
| Plus de consommateurs | Ils se partagent la file | Une partition n'a qu'un consommateur par groupe : au-delà, ils attendent |
| Retry avec délai, file des rejets | Dans le broker : TTL et DLX (notre code) ; depuis 4.3, retry différé natif des *quorum queues* | Dans l'application : topics de retry et de rejet (`@RetryableTopic` de Spring Kafka) |
| Forces | Routage (exchanges), accusé par message, peu de mémoire à vide | Historique relisible, débit, plusieurs lecteurs indépendants |
| Limites ici | Pas d'historique sur une file ; un seul nœud ne réplique rien | Plus de concepts (partitions, offsets) ; retry et rejet fournis par Spring Kafka, mais à écrire en .NET (`DÉDUIT` : la documentation du client .NET de Confluent ne décrit que la lecture et les positions) |

**La nuance à connaître à l'oral.** Kafka a aussi un mode « file », les *share groups* : prêt pour la production depuis Kafka 4.2, avec une file des rejets depuis 4.4. Mais il ne nous sert pas aujourd'hui :

- la documentation de Confluent dit qu'il n'existe que pour les clients Java ;
- la bibliothèque C que les clients Python et .NET utilisent n'en a qu'une préversion (librdkafka 2.15.0), et les notes du client .NET 2.15 à 2.16 n'en parlent pas.

Nos services métier, Saga comprise, sont en Python et en .NET. Spring Kafka le propose depuis sa version 4.0, sans traitement par lots ni réponses.

**À ne pas dire** : « seul Kafka sait rejouer » (les *streams* RabbitMQ le font) ; « Kafka est basé sur MQTT » (page de cours, probablement fausse : [course-relevance.md](course-relevance.md)).

**Truquée ou creuse si** : RabbitMQ est réglé avec soin et Kafka laissé par défaut (ou l'inverse) ; on annonce des débits mesurés sur un seul nœud d'un poste chargé ; on ne montre que le cas nominal. Parade : mêmes garanties des deux côtés (écrit confirmé, accusé après traitement, même nombre d'essais), et un scénario où Kafka gagne (le rejeu).

**Ce qui peut casser en démo** : image non téléchargée ; port déjà pris par un `port-forward` du cluster ; Kafka joint sur un autre port que celui qu'il annonce (`advertised.listeners`) ; CLI de RabbitMQ lancée avant la fin du démarrage (observé pendant l'essai : attendre la ligne « Server startup complete » des logs).

### Spring Boot contre ASP.NET Core

**Question** : « Pourquoi trois langages ? Laquelle de ces stacks tient mieux un pic ? »

- **Déjà là** : deux services ASP.NET Core (.NET 10) avec Dockerfile et charts ; la gateway et Notification en Spring Boot, à écrire.
- **À ajouter** : 1) choisir un travail identique (consommer `OrderPlaced`, ou une route protégée par JWT) ; 2) l'écrire deux fois, sans base ; 3) une image par stack avec la même règle (runtime minimal, utilisateur non root) ; 4) mesurer.
- **Critères** : démarrage jusqu'à prêt, mémoire à vide et sous charge (`docker stats`), taille d'image (`docker image inspect`), durée de construction sans puis avec cache, latence sous charge (k6 2.4.0), lignes de code et de configuration pour la même règle de sécurité.
- **Forces et limites** : les deux ont un support long ou actif (.NET 10 jusqu'au 14/11/2028 ; Spring Boot 4.2 en source ouverte jusqu'au 31/12/2027). Les deux ont une compilation native (GraalVM 25 ; Native AOT) qui réduit démarrage et mémoire, avec des restrictions : la comparer d'un seul côté fausserait tout.
- **Truquée ou creuse si** : les services d'Order et de Catalog, écrits par un autre membre et bien plus riches, sont comparés à un squelette Spring ; une image « chiseled » est opposée à une image avec un JDK complet ; une seule mesure.
- **En démo** : les chiffres de démarrage varient avec la charge du poste ; il faut montrer des mesures répétées enregistrées.
- **Poste** : ni `dotnet` ni `mvn` installés ; construction en conteneur ou avec le wrapper Maven. La CI construit en Java 21 (`.github/workflows/ci.yml`).

### Minikube contre Kind

**Question** : « Pourquoi Minikube ? » La consigne demande en plus le schéma de l'orchestrateur : le travail se recoupe.

- **Déjà là** : `infra/minikube/` (ticket GF-64) et sa note [minikube-bootstrap.md](minikube-bootstrap.md).
- **À ajouter** : installer Kind 0.33.0 (Kubernetes 1.37.0, la version que fige notre Minikube), un fichier de cluster, Metrics Server à la main (un *addon* dans Minikube), le chargement des images, puis déployer les mêmes charts.
- **Critères** : durée de création, mémoire du cluster vide, durée de chargement d'une image, étapes pour obtenir Metrics Server et un accès au service, même chart sans retouche.
- **Forces et limites** : Minikube a des addons et plusieurs drivers ; Kind tient dans des conteneurs, se décrit dans un fichier et sert souvent en CI. Kind avec Docker rootless demande cgroup v2 et la délégation du contrôleur `cpu` (présente sur le poste), et garde les limites de Docker rootless.
- **Creuse si** : on ne compare que deux commandes de démarrage. L'application n'y change rien.
- **En démo** : créer un cluster prend trop de place dans trois minutes, et le cluster du POC tient déjà 8 Gio.

C'est la paire qui demande le moins de code. Elle vaut comme repli si le temps manque pour le code.

### Keycloak contre Auth0

**Question** : « Pourquoi héberger vous-mêmes l'identité ? »

- **Déjà là** : Keycloak est le choix du POC ; les services lisent les rôles dans `realm_access.roles` (`KeycloakRoles.cs`). Le realm est à écrire (`infra/keycloak/`).
- **À ajouter** : un compte Auth0, une API, des rôles, une *Action* qui ajoute les rôles au token sous un nom d'attribut à nous (Auth0 recommande une URL comme préfixe), l'audience, puis une autre lecture des rôles dans chaque service comparé.
- **Forces et limites** : Auth0 est un service géré, gratuit jusqu'à 25 000 utilisateurs actifs par mois, sans version à héberger (nuage public ou privé) ; l'offre gratuite limite `/oauth/token` à 30 requêtes par seconde et l'API de gestion à 2. Keycloak (26.8.4) tourne en local et importe un realm au démarrage (`--import-realm`), mais on l'exploite soi-même.
- **Pourquoi l'écarter** : la démonstration dépend d'Internet et d'un compte extérieur ; le POC tourne sans cloud ; le changement touche les trois stacks.

### Autres paires

- **Django contre ASP.NET Core** : les services existants ou prévus ne font pas le même travail. Comparer deux services différents ne prouve rien.
- **PostgreSQL contre MongoDB pour Delivery** : bonne question d'architecture, mais Delivery n'est pas écrit et appartient à un autre membre.
- **REST contre événements** : un style d'échange plus que deux solutions ; la consigne attend des technologies.

## Retenu le 23/12/2026

L'essai est dans `tests/comparisons/broker/`. Il remplace la proposition du 22/12, gardée plus bas pour mémoire :

- **Un seul programme, branché aux deux brokers à la fois**, au lieu de deux profils Spring. Les deux côtés reçoivent les mêmes messages en même temps, une seule commande suffit, et il n'y a plus deux terminaux à synchroniser.
- **Trois scénarios au lieu de six** : `kept-messages` (S2 et S5), `failing-order` (S4), `four-readers` (S6, et l'ordre des messages). S1 est retiré : un seul nœud sur un poste chargé ne prouve rien sur le débit. S3 et les doublons sont laissés à GF-81, sur les vrais services.
- **Ni `mvnw`, ni `run.sh`** : l'essai se construit dans son image, et Docker Compose démarre tout, avec les mêmes commandes sous Linux et sous Windows (pas encore essayé).
- **Côté Kafka, les nouveaux essais de base de Spring Kafka** (`DefaultErrorHandler`) : ils gardent l'ordre et font attendre la partition. `@RetryableTopic` libère la partition, mais l'ordre est perdu (« you lose Kafka's ordering guarantees for that topic »).
- **Sonar** : `tests/` est classé en code de test. D'après sa documentation, un fichier visé par `sonar.test.inclusions` sort de lui-même du code principal.

### Garder l'ordre par commande avec RabbitMQ

La documentation de RabbitMQ 4.4 donne le montage : un échange `x-modulus-hash` choisit la file d'après la clé du message (ici, le numéro de commande), et chaque file n'a qu'un lecteur actif. C'est l'équivalent des partitions de Kafka.

- **Sa limite** : ajouter ou retirer une file change celle de presque toutes les clés (« the routing for almost all keys will be reshuffled »). Un autre échange, livré en plugin (*consistent hash*), en déplace moins.
- **La même chez Kafka** : ajouter des partitions peut changer celle d'une clé, et on ne peut pas en retirer.
- **Ni codé ni essayé.** Avec notre file `.retry`, un message en attente laisserait encore passer les suivants de sa commande (`DÉDUIT`).

### Réglages essayés à la place des nôtres

Le 23/12/2026, sur une copie modifiée du programme, pour savoir si nos choix font le résultat. Le README en donne la conclusion.

| Réglage changé | Scénario | Passages | Ce qu'on voit |
|---|---|---|---|
| RabbitMQ : le lecteur attend sur place, comme celui de Kafka | `failing-order` | 6 | Les huit autres commandes passent quand même |
| RabbitMQ : le même, avec 10 messages pris d'avance, comme dans Order | `failing-order` | 6 | Les commandes 5 et 8 attendent la commande 2 |
| Kafka : 6 partitions | `failing-order` | 11 | Quatre commandes en retard au lieu de deux |
| Kafka : 6 partitions | `four-readers` | 7 | 2 lecteurs sur 4 travaillent |
| Kafka : 12 partitions | `failing-order` | 11 | Quatre commandes en retard dans 9 passages, trois dans un, une dans un |
| Kafka : 12 partitions | `four-readers` | 7 | 3 lecteurs sur 4 travaillent |
| La création et la fin d'une livraison durent autant | `four-readers` | 12 | RabbitMQ : de 1 à 4 livraisons sur 6 dans le désordre, au lieu de 6. Kafka : aucune |

### Pièges rencontrés

1. **Kafka lit par défaut à partir de la fin** (`auto.offset.reset` vaut `latest`). Un service neuf ne verrait rien de l'historique : écrire `earliest`, sinon la comparaison enlève à Kafka le scénario qu'il gagne.
2. **L'image `apache/kafka` oublie ses réglages** dès qu'on lui en donne un par une variable `KAFKA_…` : les redonner tous.
3. **Sans `KAFKA_HEAP_OPTS`, Kafka réserve 1 Gio.** Un outil lancé dans son conteneur hérite de la valeur donnée au broker : lui en donner une plus petite (`docker compose exec --env KAFKA_HEAP_OPTS=-Xmx96m kafka …`).
4. **`rabbitmqctl` lancé pendant le démarrage fait tomber RabbitMQ** : le contrôle de santé ouvre seulement le port.
5. **Kafka refait le partage des partitions à chaque lecteur qui arrive** ; les autres l'apprennent à leur signal suivant, toutes les 3 secondes. N'envoyer les messages qu'une fois le partage fini.
6. **Spring AMQP retire la marque « persistant » d'un message reçu.** Sans la remettre, une copie vers `.retry` ou `.dlq` disparaît si RabbitMQ redémarre.
7. **Le client Kafka amène `lz4-java` et `snappy-java` dans des versions à faille `HIGH`** : leurs versions sont montées dans le `pom.xml`. Trivy reste vert quand il n'a pas pu lire les bibliothèques : regarder aussi la liste qu'il a lue.
8. **RabbitMQ confirme aussi un message qu'aucune file ne reçoit** : il est perdu sans erreur. Une file `.dlq` oubliée ferait donc disparaître les messages mis de côté ; l'essai demande au broker combien elle en garde.

## Protocole proposé (RabbitMQ contre Kafka)

Proposition du 22/12/2026, avec ses deux sous-parties (fichiers, démonstration) : ce qui a été fait est sous [Retenu le 23/12/2026](#retenu-le-23122026).

**Montage.** Un broker de chaque sorte, un nœud, en conteneur hors du cluster, mémoire plafonnée à 1 Gio. Une petite application Spring Boot avec deux profils (`rabbit`, `kafka`) et **un seul** traitement : lire l'enveloppe, ignorer un `eventId` déjà vu, journaliser, échouer si le message le demande. Message : l'exemple `OrderPlaced` des contrats. Garanties égales : publication confirmée (`publisher confirms` / `acks=all`), accusé après traitement (accusé manuel / *commit* après traitement), 3 essais avec délai puis rejet. File classique persistante, comme notre code ; topic à 3 partitions.

| Scénario | Ce qu'on fait | Ce qu'on note |
|---|---|---|
| S1 nominal | Publier 1 000 messages | Reçus, doublons |
| S2 consommateur arrêté | Publier 20 messages, relancer | Reçus après reprise |
| S3 mort en plein traitement | `kill -9` avant l'accusé | Messages relivrés, doublons évités |
| S4 message qui échoue | Un échec au milieu de messages sains | Délai avant rejet, les autres passent-ils, l'ordre |
| S5 rejeu | Un second lecteur arrive après coup | Messages qu'il voit |
| S6 montée en charge | 1 puis 4 consommateurs | Consommateurs actifs (lien avec le HPA) |

**Mesuré aussi** : taille de l'image (`docker image inspect`), démarrage jusqu'à prêt, mémoire à vide et après S1 (`docker stats`), lignes de code et de configuration propres à chaque broker, objets à déclarer pour S4 (files, exchanges, topics).

**Répétitions** : chaque scénario 3 fois, broker recréé à chaque fois ; les mesures de ressources 5 fois, en donnant la médiane, le minimum et le maximum. Noter la version, la date, le poste et la mémoire libre.

**Présentation** : un tableau « scénario, RabbitMQ, Kafka, ce que ça change pour la commande », puis une ligne « on garde RabbitMQ parce que… ; on prendrait Kafka si… » (historique à relire, plusieurs lecteurs indépendants, très gros débit).

**Ce que la mesure ne prouve pas** : rien sur le débit ou la latence en production (un nœud, poste chargé, pas de réplication) ; rien sur la perte du disque ou d'un nœud ; rien sur l'exploitation à long terme.

### Fichiers à créer

Sous `tests/comparisons/broker/`, hors de `services/`, `gateway/` et `apps/` : `.github/scripts/detect-modules.sh` ne regarde que ces trois dossiers.

| Fichier | Contenu |
|---|---|
| `README.md` | Lancer, scénarios, résultats |
| `pom.xml`, `mvnw`, `.mvn/` | Construction sans Maven installé |
| `src/main/java/…` | Le traitement commun, puis un adaptateur par broker |
| `src/main/resources/application-{rabbit,kafka}.yml` | Réglages de chaque profil |
| `run.sh` | Démarrer et arrêter les brokers (versions figées en tête), jouer un scénario |
| `results/` | Mesures brutes (CSV) et journaux |

À régler dans la même PR : `sonar-project.properties` analyse tout le dépôt (`sonar.sources=.`) ; ce code de démonstration sans tests pourrait bloquer le Quality Gate (`DÉDUIT`). Trivy verra aussi ses dépendances.

### Démonstration de trois minutes

Avant : images téléchargées, brokers démarrés, deux terminaux côte à côte, RabbitMQ à gauche.

| Temps | Montrer | Phrase |
|---|---|---|
| 0:00 | La question et le schéma de la Saga | « Que devient une commande quand un service tombe ? » |
| 0:20 | S2 : consommateur arrêté puis relancé | « Les deux gardent les messages. » |
| 0:50 | S4 : un message qui échoue, vu dans la file de rejet | « RabbitMQ le gère dans le broker ; avec Kafka, l'application monte des topics en plus. » |
| 1:40 | S5 : un second lecteur | « Ici Kafka gagne : il relit tout. » |
| 2:10 | S6 : 4 consommateurs, 3 partitions | « Avec Kafka, le quatrième attend. » |
| 2:40 | Tableau et conclusion | Le choix, et ce qui le ferait changer |

**Secours** : une capture vidéo de la même séquence, et les journaux de `results/`. Si un broker ne démarre pas, passer à la vidéo sans essayer de réparer en direct.

## Essai jetable du 22/12/2026

Fait pour vérifier que la démonstration est faisable sur le poste (Linux 7.2, i5-13600KF, 32 Go, swap plein, Podman rootless), avec les images officielles `rabbitmq:4.4-management` et `apache/kafka:4.4.0`, plafonnées à 1 Gio. Ce ne sont pas les mesures du protocole.

| | RabbitMQ 4.4.2 | Kafka 4.4.0 |
|---|---|---|
| Image (décompressée) | 306 Mo | 460 Mo |
| Démarrage, 3 essais | 2,3 ; 2,1 ; 1,8 s | 3,4 ; 3,0 ; 3,0 s |
| Mémoire 90 s après le démarrage, 1 mesure | 129,7 Mo | 326,5 Mo |

- Les démarrages ne se comparent pas strictement : « prêt » est une ligne de log pour RabbitMQ, une commande `kafka-topics.sh --list` qui répond pour Kafka.
- RabbitMQ : message publié, lu avec accusé, seconde lecture vide.
- Kafka : le groupe `g1` lit le message, ne le relit pas ensuite ; le groupe `g2` le lit à son tour.

## Sources

Lues le 22/12/2026.

- RabbitMQ : [versions](https://www.rabbitmq.com/release-information), [quorum queues et retry différé](https://www.rabbitmq.com/docs/quorum-queues), [streams](https://www.rabbitmq.com/docs/streams), [accusés et relivraison](https://www.rabbitmq.com/tutorials/amqp-concepts).
- Kafka : [versions](https://kafka.apache.org/community/downloads/), [conception](https://kafka.apache.org/44/design/design/) (partitions et ordre), [notes de montée de version](https://github.com/apache/kafka/blob/trunk/docs/getting-started/upgrade.md) (*share groups* 4.2, rejets 4.4), [*share consumers*, Java seulement](https://docs.confluent.io/platform/current/clients/share-consumers.html), [librdkafka 2.15.0](https://github.com/confluentinc/librdkafka/releases/tag/v2.15.0), [client .NET](https://github.com/confluentinc/confluent-kafka-dotnet/releases).
- Spring : [versions](https://api.spring.io/projects/spring-boot/generations), [prérequis](https://docs.spring.io/spring-boot/system-requirements.html), [retries de Spring Kafka](https://docs.spring.io/spring-kafka/reference/retrytopic.html), [*share consumers*](https://docs.spring.io/spring-kafka/reference/kafka/kafka-queues.html).
- .NET : [support](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core), [Native AOT](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/).
- Kind : [version 0.33.0](https://github.com/kubernetes-sigs/kind/releases/tag/v0.33.0), [rootless](https://kind.sigs.k8s.io/docs/user/rootless/). k6 : [version 2.4.0](https://github.com/grafana/k6/releases/tag/v2.4.0).
- Auth0 : [tarifs](https://auth0.com/pricing), [limites de l'offre gratuite](https://auth0.com/docs/troubleshoot/customer-support/operational-policies/rate-limit-policy/rate-limit-configurations/free-public), [modes de déploiement](https://auth0.com/docs/deploy-monitor/deployment-options), [attributs ajoutés au token](https://auth0.com/docs/secure/tokens/json-web-tokens/create-custom-claims).
- Keycloak : [version 26.8.4](https://github.com/keycloak/keycloak/releases/tag/26.8.4), [import d'un realm](https://www.keycloak.org/server/importExport).

Lues le 23/12/2026, pour « Retenu le 23/12/2026 ».

- RabbitMQ : [garder l'ordre des messages](https://www.rabbitmq.com/docs/queues#preserving-message-order), [échange `x-modulus-hash`](https://www.rabbitmq.com/docs/modulus-hash-exchange), [ce qu'une confirmation veut dire](https://www.rabbitmq.com/docs/confirms) (piège 8).
- Client .NET de Confluent : [lecture et positions](https://docs.confluent.io/kafka-clients/dotnet/current/overview.html), sans un mot sur les nouveaux essais ni sur la mise de côté.
- Kafka 4.4.0 : [durée de garde, `retention.ms`](https://kafka.apache.org/44/configuration/topic-configs/#topicconfigs_retention.ms), [ajouter des partitions](https://kafka.apache.org/44/operations/basic-kafka-operations/) ; dans le code, `ConsumerConfig.java` (valeurs par défaut des pièges 1 et 5), `KafkaDockerWrapper.scala` (piège 2) et `kafka-server-start.sh` (piège 3).
- Spring : [ce que `@RetryableTopic` fait perdre](https://docs.spring.io/spring-kafka/reference/retrytopic/how-the-pattern-works.html) ; dans le code de Spring AMQP 4.2.1, `DefaultMessagePropertiesConverter.java` (piège 6).
- Sonar : [motifs des fichiers de test](https://docs.sonarsource.com/sonarqube-cloud/managing-your-projects/project-analysis/setting-analysis-scope/excluding-files-based-on-patterns).
- Pièges 4 et 7 : vus pendant les essais.

## Limites

- L'essai du 23/12 ne couvre ni S1 ni S3, et ses résultats viennent d'un seul poste, sous Linux.
- Le tableau des comportements vient de la documentation, sauf ce que les deux essais montrent : messages gardés, rejeu, mise de côté, ordre, lecteur de trop.
- Kind, Auth0, et la comparaison Spring / ASP.NET : rien n'a été lancé.
- La présence des rôles d'Auth0 dans son offre gratuite n'a pas été vérifiée.
- L'absence de *share consumer* en .NET vient des notes de version et d'une page de Confluent, pas d'un essai.
- Les contrats et le code RabbitMQ cités sont dans des PR pas encore fusionnées : ils peuvent changer. Les contrats sont une proposition (D-19).
- La machine de la soutenance n'est pas connue.

## Pourra resservir pour

GF-95, GF-61 (consommateur de Notification), GF-41 à GF-43 (Saga), GF-70 (contrats), GF-81 (démonstration de résilience), GF-85 (répétition).
