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
- **Reconnexion** : la récupération automatique (`AutomaticRecoveryEnabled`, `TopologyRecoveryEnabled`)
  rétablit la connexion, les files et les consommateurs.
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
- Documentation de JsonSchema.Net : <https://docs.json-everything.net/schema/basics>, lue via
  Context7 pour la version actuelle. Context7 n'a pas d'index propre à la version 9.

## Limites

- Les files sont des files classiques. Les quorum queues, qui ont leur propre limite de
  redeliveries (`x-delivery-limit`), n'ont pas été évaluées.
- La compatibilité avec les clients Django et Spring n'a pas été testée (critère de GF-70).

## Pourra resservir pour

GF-70 (contrats), GF-41 à GF-43 (Saga), GF-48 (Payment), GF-61 (Notification), et GF-81
(démonstration de la redelivery).
