# RabbitMQ et Kafka : les mêmes messages, côte à côte

Une commande fait échouer le paiement à chaque essai : que deviennent les autres ? Ce programme pose cette
question, et deux autres, à RabbitMQ et à Kafka en même temps, avec les mêmes messages de la Saga.
L'écran montre les deux réponses côte à côte.

C'est la comparaison de deux solutions techniques demandée au bloc 3 (décision D-32 du
[livret](../../../docs/livret-scrum.md#5-décisions-déquipe)). Elle explique pourquoi la Saga passe par
RabbitMQ ; elle ne rouvre pas ce choix.

## Les mots utiles

| Mot | Ce qu'il veut dire ici |
|---|---|
| **Broker** | Le programme qui reçoit les messages d'un service et les donne aux autres : RabbitMQ ou Kafka |
| **Lecteur** | Ce qui prend les messages pour un service, comme un pod. Ici, un thread : `payment-1`, `payment-2`… |
| **File** (RabbitMQ) | Une par service. Un message traité en sort |
| **Topic** (Kafka) | Un journal commun à tous les services. Un message lu y reste, 7 jours par défaut ([réglable](https://kafka.apache.org/44/configuration/topic-configs/#topicconfigs_retention.ms)) |
| **Partition** (Kafka) | Un morceau du topic, ici 3. Le numéro de commande choisit la partition : elle porte donc plusieurs commandes, et garde les messages de chacune dans l'ordre. Dans un service, une partition n'a qu'un lecteur |
| **Mise de côté** | Après 4 échecs, le message part dans une file (`.dlq`) ou un topic (`-dlt`) à part, pour être regardé plus tard |

## Lancer la comparaison

Il faut seulement Docker. Les commandes se tapent dans ce dossier et sont les mêmes dans PowerShell, dans
Git Bash et sous Linux (essayées sous Linux, pas encore sous Windows). Les passer une fois la veille d'une
démonstration : tout se télécharge alors.

```bash
docker compose build comparison
docker compose up --detach --wait

docker compose run --rm comparison kept-messages
docker compose run --rm comparison failing-order
docker compose run --rm comparison four-readers
```

Un scénario prend de 4 à 11 secondes sur le poste d'essai (mesuré sans le cluster), et jusqu'à 30 quand ce poste
est très occupé. Il se relance sans rien nettoyer. Le programme se contrôle lui-même : chaque colonne finit par
« comme attendu » et il rend 0 ; sinon par « PAS COMME ATTENDU » et il rend 1. Pour la mise de côté, c'est le
broker qui répond : le programme lui demande combien de messages il garde à part.

**Vérifier qu'il sait échouer.** Avec ce réglage, un service neuf ne relit plus l'historique de Kafka ; au
bout de 30 secondes, la colonne de Kafka finit par « PAS COMME ATTENDU » :

```bash
docker compose run --rm comparison kept-messages --spring.kafka.consumer.auto-offset-reset=latest
```

**Voir la mise de côté avec les outils des brokers**, après `failing-order`, sous Linux ou dans PowerShell.
Une file `payment-….dlq` et un topic `orders-…-dlt` contiennent chacun un message. Kafka l'écrit
`orders-…-dlt:0:1` : partition 0, 1 message.

```bash
docker compose exec rabbitmq rabbitmqctl list_queues name messages
docker compose exec --env KAFKA_HEAP_OPTS=-Xmx96m kafka /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server kafka:9092 --topic "orders-.*"
```

**Tout arrêter**, à la fin : les brokers restent allumés jusque-là.

```bash
docker compose down --volumes
```

## Ce qu'on voit

Trois passages complets, avec leur date, sont dans [`results/`](results/). Plus bas, « essayé » veut dire autre
chose : vu le 23/12/2026 sur une copie modifiée de ce programme
([détail](../../../docs/recherches/technical-solutions-comparison.md#réglages-essayés-à-la-place-des-nôtres)).

| Scénario | RabbitMQ | Kafka | Ce que ça change pour une commande |
|---|---|---|---|
| `kept-messages` : `payment` traite la commande 1 et s'arrête ; trois commandes partent, il revient. Puis `statistics`, un service neuf, arrive, et une cinquième commande part | `payment` reprend où il en était : il lit les trois commandes manquées, pas la première. **Inconvénient** : `statistics` ne voit que ce qui part après son arrivée | `payment` reprend où il en était, lui aussi. **Avantage**, dans ce montage : `statistics` relit tout depuis le début | Un paiement arrêté proprement ne perd aucune commande et n'en relit aucune, avec les deux. Un service ajouté plus tard ne connaît les anciennes commandes qu'avec Kafka ; avec RabbitMQ, il faudrait un *stream* (plus bas) |
| `failing-order` : neuf commandes, trois lecteurs ; la commande 2 échoue quatre fois, puis est mise de côté | **Avantage** : les huit autres passent tout de suite. **Inconvénient** : dans ce montage, c'est notre code qui gère `.retry` et `.dlq` ; côté Kafka, Spring Kafka s'en charge | **Inconvénient** : les commandes 3 et 6, dans la même partition que la 2, attendent environ 6 secondes | Avec Kafka, un client attend à cause de la commande d'un autre |
| `four-readers` : quatre lecteurs, et pour chaque livraison sa création (`DeliveryCreated`), longue à traiter, puis aussitôt sa fin (`DeliveryCompleted`), courte | **Avantage** : les quatre travaillent. **Inconvénient** : au moins une livraison est terminée avant d'être créée | **Inconvénient** : trois travaillent, le quatrième attend. **Avantage** : chaque commande garde son ordre | Au pic, les quatre pods travaillent avec RabbitMQ, mais la Saga peut apprendre la fin d'une livraison avant sa création |

**Une limitation de chacun :**

- **RabbitMQ** ne garde l'ordre par commande qu'avec un autre montage (plus bas). Y changer le nombre de
  files déplace presque toutes les commandes d'une file à l'autre
  ([doc de RabbitMQ](https://www.rabbitmq.com/docs/modulus-hash-exchange)).
- **Kafka** n'a pas, dans un service, plus de lecteurs utiles que de partitions. On ne peut pas retirer de
  partitions, et en ajouter peut changer celle d'une commande, donc son ordre
  ([doc de Kafka](https://kafka.apache.org/44/operations/basic-kafka-operations/)).

**Ce que `four-readers` exagère :** nous avons choisi les durées, 300 ms pour la création et 10 ms pour la fin.
C'est ce qui met les six livraisons dans le désordre ; avec deux durées égales, il en reste de une à quatre sur
six (essayé). Et dans l'application, le livreur livre entre ces deux messages
([parcours](../../../docs/architecture-technique.md#3-parcours-fonctionnel-minimal), étapes 10 à 16) ; ils ne
se suivent pas de si près. Le cas réel est le risque APP-15 de la
[stratégie de tests](../../../docs/test-strategy.md#31-applicatif) : une création de livraison échoue une
fois, et l'annulation passe devant.

## La comparaison est-elle juste ?

- **Pareil des deux côtés :** le même traitement, les mêmes messages dans le même ordre, un envoi confirmé
  par le broker, un message tenu pour traité seulement après le travail, trois nouveaux essais espacés de
  2 secondes, puis la mise de côté.
- **Où attend un message qui échoue, c'est notre choix.** Avec RabbitMQ, il attend dans une file `.retry`, comme
  dans Order, et le lecteur passe au message suivant. Avec Kafka, nous gardons le réglage de base de Spring
  Kafka : le lecteur attend sur place, et sa partition avec lui.
  - **Si le lecteur de RabbitMQ attend sur place, lui aussi** (essayé), les huit autres commandes passent quand
    même : les deux autres lecteurs se servent dans la même file. Mais s'il prend 10 messages d'avance, comme
    dans Order, il en retient deux.
  - **Avec Kafka, `@RetryableTopic`** libère la partition, mais perd l'ordre. Et il n'existe que dans Spring,
    alors que nos services métier sont en ASP.NET Core et en Django.
- **3 partitions pour quatre lecteurs, c'est notre choix aussi.** Avec 6 ou 12 partitions (essayé), sur nos
  quelques commandes, un lecteur au moins de `four-readers` reste sans travail ; et dans `failing-order`, la
  commande 2 en retarde le plus souvent quatre au lieu de deux, car le lecteur qui attend tient alors plusieurs
  partitions. Avec beaucoup plus de commandes, le travail se répartirait mieux (déduit, pas essayé).
- **Kafka garde d'office l'ordre de chaque commande, et le paie :** les autres commandes de la partition
  attendent.
- **RabbitMQ sait le garder aussi**, avec un montage que nous n'avons ni codé ni essayé : un échange
  `x-modulus-hash` vers plusieurs files, et un seul lecteur actif par file
  ([doc](https://www.rabbitmq.com/docs/queues#preserving-message-order)). Même là, un message parti attendre
  dans `.retry` laisse passer les suivants de sa commande (déduit de ce montage, pas essayé).
- **Deux réglages diffèrent du service Order :** il attend 5 secondes entre deux essais, et chaque lecteur
  prend 10 messages d'avance au lieu d'un.

## Conclusion : on garde RabbitMQ

Une commande qui échoue n'arrête pas les autres, et les quatre lecteurs travaillent.

L'ordre que RabbitMQ peut perdre se règle dans le service. APP-15 le demande pour les deux cas :

- un événement arrivé trop tard « est ignoré et tracé, sans faire reculer l'état » ;
- un événement arrivé trop tôt, comme dans `four-readers`, n'est pas jeté : « les mêmes messages envoyés dans
  l'ordre inverse donnent le même état final ».

La Saga tient cette règle : voir « Rien ne recule » et « Désordre de Delivery » dans
[ses règles](../../../docs/saga-state-machine.md#règles).

**On prendrait Kafka** pour relire l'historique, tant que Kafka le garde, ou pour avoir l'ordre par commande sans
montage de plus.

Les deux savent en faire plus que ce programme ne montre : RabbitMQ a des *streams*, qui se relisent aussi, et
Kafka un mode file, les *share groups*. Détails et sources :
[note de recherche](../../../docs/recherches/technical-solutions-comparison.md).

## Ce que l'essai ne prouve pas

- **Rien sur la vitesse :** un seul nœud de chaque, sur un poste qui fait tourner d'autres programmes. Les
  temps affichés servent à lire l'ordre des événements.
- **Rien sur la mémoire :** celles de `results/` ne se comparent pas, car nous fixons celle de Kafka dans
  [`compose.yaml`](compose.yaml).
- **Ni l'arrêt brutal ni les doublons :** les [pannes provoquées](../../resilience/README.md) les montrent sur
  les vrais services.

## La démonstration, en trois minutes

Avant : les brokers démarrés, et une fenêtre large d'au moins 115 caractères.

| Temps | Montrer |
|---|---|
| 0:00 | La question : que deviennent les autres commandes quand une échoue toujours ? |
| 0:15 | `kept-messages` |
| 0:55 | `failing-order` |
| 1:40 | `four-readers` |
| 2:15 | Le tableau « Ce qu'on voit », et une limitation de chacun |
| 2:40 | La conclusion |

**Secours**, si un broker ne démarre pas : une vidéo des trois scénarios, à filmer avant et à garder hors de
Git, puis les sorties de `results/`.

**Mémoire :** l'essai prend au plus la somme des trois `mem_limit` de `compose.yaml`. Si le cluster de la
démonstration tourne aussi, il faut en plus sa mémoire et la marge que garde son script
([Minikube](../../../infra/minikube/README.md#démarrer)) : 10 752 Mio libres avant de l'allumer (8 192 +
1 024 + 1 536, calcul du 23/12/2026). Sur un PC Windows de 16 Go, Docker n'en a pas autant :
[arrêter le cluster](../../../infra/minikube/README.md#se-servir-du-cluster), ou prendre un second PC.

## Refaire les preuves

Ce bloc, à lancer sous Linux dans ce dossier, réécrit les trois fichiers de `results/`. Chaque passage repart
de brokers neufs.

```bash
mkdir -p results
for run in 1 2 3; do
  docker compose down --volumes && docker compose up --detach --wait
  { date --iso-8601=seconds; uname -sr; free -m; docker compose images
    for scenario in kept-messages failing-order four-readers; do docker compose run --rm -T comparison "$scenario"; echo "code $?"; done
    docker stats --no-stream --format '{{.Name}} {{.MemUsage}}' $(docker compose ps --quiet)
    docker compose exec -T rabbitmq rabbitmqctl list_queues name messages
    docker compose exec -T --env KAFKA_HEAP_OPTS=-Xmx96m kafka /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server kafka:9092 --topic "orders-.*"; } > "results/run-$run.txt" 2>&1
done
docker compose down --volumes
```

La CI ne construit pas ce programme : ses bibliothèques et ce qu'il recopie d'Order se suivent à la main
(limite DL-26 du [livret](../../../docs/livret-scrum.md#7-bis-dettes-et-limites-acceptées)).
