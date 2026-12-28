# RabbitMQ depuis .NET

## Question

18/12/2026, GF-39 : avec quelle bibliothèque et quelle API Order Service (.NET 10) publie et
consomme des messages RabbitMQ que Django et Spring doivent aussi lire ? Comment valider les
schémas JSON des messages dans les tests ?

28/12/2026, GF-81 : comment tuer un service entre l'écriture d'un message dans sa base et son accusé
de réception, pour montrer une vraie relivraison et un seul traitement ?

## Réponse

- **RabbitMQ.Client 7.3.1** (le client officiel, licence libre) : depuis la version 7, l'API est
  entièrement asynchrone :
  - connexion et canal : `ConnectionFactory.CreateConnectionAsync`, `CreateChannelAsync` ;
  - publication : `BasicPublishAsync` ;
  - consommation : `AsyncEventingBasicConsumer.ReceivedAsync`, `BasicAckAsync` et `BasicNackAsync`.
- **Confirmations du broker** : `new CreateChannelOptions(publisherConfirmationsEnabled: true,
  publisherConfirmationTrackingEnabled: true)`. Sur un tel canal, `await BasicPublishAsync(...)`
  attend l'accusé du broker et lève une `PublishException` en cas de refus. C'est ce qui permet
  à l'outbox de ne marquer un message publié qu'après confirmation.
- **Reconnexion** (revu le 28/12/2026, GF-115) : le client sait rétablir seul la connexion, les
  files et les consommateurs (`AutomaticRecoveryEnabled` et `TopologyRecoveryEnabled`, tous deux
  actifs par défaut). Dans la Saga et Order, ce rétablissement est coupé, et chaque service ouvre
  lui-même une nouvelle connexion :
  - ce qui a été vu : après une coupure du broker, les messages de l'outbox repartaient, mais plus
    personne n'écoutait les files jusqu'au redémarrage du service ;
  - pourquoi : le publieur jetait la connexion fermée pour en ouvrir une autre. Or `DisposeAsync`
    arrête aussi le rétablissement du client, le seul qui devait relancer l'écoute ;
  - maintenant : la boucle qui sert au premier démarrage sert aussi après une coupure. L'événement
    `IChannel.ChannelShutdownAsync` dit au consommateur que son écoute est finie. S'abonner à un
    canal déjà fermé appelle le gestionnaire tout de suite : la fermeture n'est pas manquée ;
  - la connexion fermée ne doit pas être jetée : le client prévient ses canaux l'un après l'autre, et
    attend chaque fois la fin du message en traitement. `DisposeAsync` appelé avant la fin coupe
    cette annonce : une file reste sans écoute, et un envoi attend sa confirmation pour toujours. Une
    connexion fermée dont le rétablissement est coupé ferme elle-même sa socket ;
  - un essai de connexion dure 30 s au plus par défaut (`RequestedConnectionTimeout`). Quand Kubernetes
    recrée le pod de RabbitMQ, un essai peut partir vers l'ancienne adresse, qui ne répond plus : la
    Saga a ainsi attendu 30 s, alors que RabbitMQ était revenu en 4 s. Ce délai est ramené à 5 s ;
  - pour jouer la coupure dans un test : `rabbitmqctl stop_app`, puis `start_app`. Le port publié
    par Docker reste le même, alors qu'il change si on arrête puis relance le conteneur.
- **MassTransit** a été écarté : il ajoute sa propre enveloppe aux messages, qu'il faudrait
  adapter pour Django et Spring, et sa version 9 est devenue payante (ce dernier point vient de
  la mémoire du modèle, non revérifié).
- **JsonSchema.Net 9.7.3** (json-everything) valide les schémas JSON 2020-12 :
  - construire un schéma avec `JsonSchema.Build(JsonElement, BuildOptions)`, puis valider avec
    `schema.Evaluate(JsonElement, EvaluationOptions)` ;
  - un `SchemaRegistry` commun résout les `$ref` entre fichiers par leur `$id`.
- **Tests d'intégration** : Testcontainers.RabbitMq 4.17.0 lance un vrai broker dans Docker.

### Montrer une relivraison

Le cas choisi est celui de la Saga, qui reçoit la commande d'un client. Joué 10 fois le 28/12/2026 dans
Minikube, dont 2 sur la machine de GitHub : à chaque fois, une relivraison de plus et un seul paiement. La
Saga est arrêtée 1 ou 2 secondes après la commande.

- **RabbitMQ redonne le message tout seul.** Un message pas encore acquitté revient dans sa file dès que
  la connexion se ferme, donc quand le pod meurt.
- **L'instant est trop court pour être visé** (`DÉDUIT`) : dans `SagaEventConsumer.cs`, l'accusé suit
  l'écriture à la ligne suivante.
- **PostgreSQL permet de le faire durer.** Avec `synchronous_standby_names`, chaque écriture attend
  l'accord d'une copie de secours. Si cette copie n'existe pas, l'écriture est faite sur le disque, mais le
  service n'en a pas la réponse. Les lectures passent toujours. `ALTER SYSTEM` est refusé dans une
  transaction : l'envoyer seul, puis lancer `SELECT pg_reload_conf()`.
- **Reconnaître la bonne attente.** Dans `pg_stat_activity`, elle s'appelle `SyncRep`. La transaction garde
  ses verrous pendant ce temps : dans `pg_locks`, celui de la table `processed_messages` dit que c'est le
  traitement d'un message, et pas l'envoi de l'outbox.
- **Rendre la base avant 30 secondes.** Npgsql abandonne une commande au bout de ce délai, que rien ne
  change chez nous. PostgreSQL répond alors que l'écriture est faite, avec un simple avertissement : le
  message serait acquitté, sans relivraison (`DÉDUIT`). `ALTER SYSTEM RESET synchronous_standby_names`, puis
  `pg_reload_conf()`, réveille ce qui attendait.
- **Compter la relivraison.** RabbitMQ donne `rabbitmq_global_messages_redelivered_total` sur son port
  15692. La Saga compte les messages qu'elle a déjà traités : `goodfood_messages_handled_total`, issue
  `already_done`, sur son port 8081. Ce compteur repart de zéro avec le pod.
- **Lire la file.** Dans `rabbitmqctl list_queues`, la colonne `messages` compte aussi les messages pas
  encore acquittés.
- **Arrêter un pod d'un coup.** `kubectl delete pod --grace-period=1` coupe court à la pause d'arrêt que
  d'autres services ont dans leur chart, comme Order ; la Saga n'en a pas. Kubernetes laisse quand même
  2 secondes au service.
- **Écarté : un verrou sur la table.** La Saga attendrait avant d'écrire. La relivraison se verrait, pas le
  doublon évité.

## Sources

- Documentation et code du client : <https://github.com/rabbitmq/rabbitmq-dotnet-client>, lus
  via Context7.
  - Exemple `PublisherConfirms` : options de canal et propriété `Persistent`.
  - `Channel.BasicPublish.cs` : l'attente de la confirmation dans `BasicPublishAsync`.
  - Tests `TestAsyncConsumer` : `BasicQosAsync`, accusés manuels.
  - Reconnexion, code de la version 7.3.1 (tag `v7.3.1`), lu le 28/12/2026 : `ConnectionFactory.cs`
    (valeurs par défaut, dont les 30 s de connexion), `Impl/AutorecoveringConnection.cs`
    (`DisposeAsync`), `Impl/Channel.cs` (`ChannelShutdownAsync`, `OnSessionShutdownAsync`),
    `Impl/Connection.cs` (`OnShutdownAsync`, `FinishCloseAsync`) et `Impl/SessionBase.cs`
    (`OnSessionShutdownAsync`).
- Essais du 28/12/2026 avec `rabbitmq:4-management-alpine` : `SagaReconnectionTests` (Saga) et
  `ReconnectionTests` (Order), et un conteneur jetable pour le port. La coupure au repos échoue sur le
  code d'avant GF-115 ; la coupure pendant un traitement échoue si la connexion fermée est jetée.
- Essai jetable du même jour : connexion TCP coupée net 40 fois de suite sous charge, dans chaque
  service. Les files ont été écoutées de nouveau à chaque fois.
- Essai du même jour dans Minikube, sans Delivery : pod de RabbitMQ supprimé, puis recréé par
  Kubernetes à une autre adresse. Avant GF-115, 28 commandes sur 29 n'ont jamais été payées ; après,
  toutes l'ont été, sans redémarrer aucun service.
- Relivraison jouée par [`run-failures.sh`](../../tests/resilience/README.md) le même jour : 8 passages sur un
  PC sous Linux, 2 dans la CD (<https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/52225966042>
  et <https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/52227368052>).
- Documentation de JsonSchema.Net : <https://docs.json-everything.net/schema/basics>, lue via
  Context7 pour la version actuelle. Context7 n'a pas d'index propre à la version 9.
- Pour la relivraison, lus le 28/12/2026 :
  - RabbitMQ : [accusés de réception](https://github.com/rabbitmq/rabbitmq-website/blob/main/docs/confirms.md)
    (« automatically requeued »),
    [mesures](https://github.com/rabbitmq/rabbitmq-server/blob/v4.4.2/deps/rabbitmq_prometheus/metrics.md)
    (« Total number of messages redelivered to consumers ») et aide de `rabbitmqctl` 4.4.2 (« The sum of
    ready and unacknowledged messages »).
  - PostgreSQL 17 : [copie synchrone](https://www.postgresql.org/docs/17/warm-standby.html#SYNCHRONOUS-REPLICATION)
    (« transaction locks continue to be held until the transfer is confirmed »),
    [`ALTER SYSTEM`](https://www.postgresql.org/docs/17/sql-altersystem.html),
    [attentes](https://www.postgresql.org/docs/17/monitoring-stats.html) (`SyncRep`),
    [verrous](https://www.postgresql.org/docs/17/explicit-locking.html), et le code qui attend et qui
    réveille : [`syncrep.c`](https://github.com/postgres/postgres/blob/REL_17_STABLE/src/backend/replication/syncrep.c).
  - Npgsql 10.0.0 : [`NpgsqlCommand.cs`](https://github.com/npgsql/npgsql/blob/v10.0.0/src/Npgsql/NpgsqlCommand.cs)
    (`DefaultTimeout`, 30 s).
  - Kubernetes 1.37 :
    [`kuberuntime_container.go`](https://github.com/kubernetes/kubernetes/blob/release-1.37/pkg/kubelet/kuberuntime/kuberuntime_container.go)
    (`killContainer`, « always give containers a minimal shutdown window »).

## Limites

- Les files sont des files classiques. Les quorum queues, qui ont leur propre limite de
  redeliveries (`x-delivery-limit`), n'ont pas été évaluées.
- La compatibilité avec les clients Django et Spring n'a pas été testée (critère de GF-70).
- Une file supprimée pendant que la connexion reste ouverte n'est pas couverte : RabbitMQ arrête
  alors l'écoute sans fermer le canal, et le consommateur ne la reprend pas (`DÉDUIT` du code du
  client, pas essayé).
- Un réseau coupé sans fermeture propre, que le client ne voit que par son heartbeat, n'a pas été
  essayé.
- La relivraison n'a été montrée que pour la Saga. Ce que devient le message quand on ne rend pas sa base avant
  30 secondes reste `DÉDUIT` : le script s'arrête avant.

## Pourra resservir pour

GF-70 (contrats), GF-41 à GF-43 (Saga), GF-48 (Payment), GF-61 (Notification), et GF-81
(démonstration de la redelivery).
