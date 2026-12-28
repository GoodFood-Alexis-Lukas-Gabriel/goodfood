# RabbitMQ depuis .NET

## Question

18/12/2026, GF-39 : avec quelle bibliothèque et quelle API Order Service (.NET 10) publie et
consomme des messages RabbitMQ que Django et Spring doivent aussi lire ? Comment valider les
schémas JSON des messages dans les tests ?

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
- Documentation de JsonSchema.Net : <https://docs.json-everything.net/schema/basics>, lue via
  Context7 pour la version actuelle. Context7 n'a pas d'index propre à la version 9.

## Limites

- Les files sont des files classiques. Les quorum queues, qui ont leur propre limite de
  redeliveries (`x-delivery-limit`), n'ont pas été évaluées.
- La compatibilité avec les clients Django et Spring n'a pas été testée (critère de GF-70).
- Une file supprimée pendant que la connexion reste ouverte n'est pas couverte : RabbitMQ arrête
  alors l'écoute sans fermer le canal, et le consommateur ne la reprend pas (`DÉDUIT` du code du
  client, pas essayé).
- Un réseau coupé sans fermeture propre, que le client ne voit que par son heartbeat, n'a pas été
  essayé.

## Pourra resservir pour

GF-70 (contrats), GF-41 à GF-43 (Saga), GF-48 (Payment), GF-61 (Notification), et GF-81
(démonstration de la redelivery).
