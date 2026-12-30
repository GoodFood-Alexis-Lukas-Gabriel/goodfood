# Client RabbitMQ en Python : `pika`

## Question

23/12/2026, pour GF-48 : quelle API de `pika` utiliser pour lire les commandes de la Saga et publier les réponses de Payment Service, avec confirmation du broker ?

## Réponse

- `pika` 1.5.1 marque `BlockingConnection` comme dépréciée : elle sera supprimée dans la version 2.0. Le remplaçant est `pika.Connection`, qui garde les battements (`heartbeat`) dans un thread à part.
- Avec `BlockingConnection`, après `confirm_delivery()`, `basic_publish` attend la réponse du broker et lève `NackError` ou `UnroutableError`. Avec `pika.Connection`, la confirmation arrive dans une fonction de rappel, sur un autre thread : c'est au code de suivre les messages en attente.
- Payment Service traite un message à la fois et ne doit acquitter une demande qu'après la confirmation de sa copie. `BlockingConnection` suffit et reste plus simple : elle est utilisée, avec `pika<2` dans `pyproject.toml`.
- Conséquence : pendant un traitement, les battements ne partent pas. Un appel au prestataire doit donc durer nettement moins que le délai de battement négocié avec le broker.
- `consume(..., inactivity_timeout=n)` rend la main toutes les `n` secondes sans message : la même boucle peut publier l'outbox et voir une demande d'arrêt.
- Une propriété AMQP courte (`correlation_id`, `message_id`) est limitée à 255 octets, pas 255 caractères.

## Sources

- Documentation de `pika` lue avec Context7 (`/pika/pika`) : `docs/modules/adapters/blocking.md`, `docs/modules/adapters/thread_safe.md`, `docs/examples/publisher_confirms_threaded.md`.
- Code de `pika` 1.5.1 installé (`adapters/thread_safe_connection.py`) et avertissement affiché par les tests.
- Essai local avec RabbitMQ 4.3.9 et PostgreSQL 17 : arrêt puis redémarrage de chacun pendant que `run_messaging` tourne ; le service se reconnecte et la commande suivante est payée.

## Limites

- `pika.Connection` n'a pas été essayée.
- Le comportement quand un appel dépasse le délai de battement n'a pas été mesuré.
- La date de sortie de `pika` 2.0 n'a pas été cherchée.

## Pourra resservir pour

GF-47 (délai maximal des appels à Stripe), GF-49 (image et sondes), et un autre service Python qui utiliserait RabbitMQ.
