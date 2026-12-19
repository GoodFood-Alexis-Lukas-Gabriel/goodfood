# Patterns de structure : grille de décision

Grille lue par le skill `tradeoffs`. C'est un conseil général, jamais la pratique d'un projet (règles communes, partie 3).

Référentiels (cités ligne par ligne par les codes ci-dessous) :
- **[AZ]** Azure Architecture Center, *Cloud design patterns* : un catalogue sans technologie (« valable pour tout système distribué… sur Azure, d'autres clouds ou en local »), chaque pattern avec son problème, ses points d'attention et ses compromis. Sa règle vaut ici : choisir un pattern à partir du problème, pas de la technologie.
- **[AWS]** AWS Prescriptive Guidance, *Cloud design patterns* (hexagonal architecture).
- **[PoEAA]** Martin Fowler, *Patterns of Enterprise Application Architecture* (logique métier, Service Layer, Remote Facade, DTO). Les patterns de persistance sont dans les principes de modélisation du skill `data-model`.
- **[EIP]** Hohpe et Woolf, *Enterprise Integration Patterns* : la messagerie, quel que soit le broker.
- **[MS.io]** Chris Richardson, *microservices.io* : des patterns reliés par le problème que chacun crée.
- **[W]** les skills de wshobson/agents résumés (`architecture-patterns`, `microservices-patterns`, `cqrs-implementation`, `event-store-design`, `saga-orchestration`, `workflow-orchestration-patterns`), sans leurs exemples de code.
- **[R]** écrit pour cette grille (aucun référentiel ne le donne sous cette forme).

Échelle de portée : **fonctionnalité** (un flux, un contrôleur ou une page) · **module** (un paquet ou un dossier de fonctionnalité) · **application** (transverse, un seul déployable) · **distribué** (plusieurs déployables, un broker ou un moteur externe).

Retour arrière : **facile** (renommer ou déplacer, annulation locale) · **moyen** (plusieurs modules ou un contrat) · **difficile** (données en base, historique ou topologie).

## Structure de l'application
| Pattern | Quand l'utiliser | Pas quand | Portée | Coût | Retour arrière | Prérequis |
|---|---|---|---|---|---|---|
| **Layered (contrôleur → service → repository)** [PoEAA, R] | CRUD et règles métier dans un seul déployable | Les layers ne font que passer l'appel, sans logique | application | faible | moyen | Le sens des dépendances est imposé (tests d'architecture) |
| **Modular monolith** [R] | Plusieurs domaines métier qui doivent évoluer séparément dans un seul déployable | Petite appli avec un seul domaine | application | moyen | moyen | Des frontières de modules et une API publique par module, sans accès au repository d'un autre module |
| **Hexagonal / ports & adapters (Clean, Onion)** [AWS, W] | La logique métier doit survivre à un changement de framework ou de fournisseur. Plusieurs adapters pour un même port | Une seule source en entrée et un seul stockage en sortie, qui ne changeront pas : l'adapter n'est alors qu'une couche de plus à maintenir, avec un peu de latence [AWS] | module → application | moyen | moyen | Les ports appartiennent au cœur ; les dépendances pointent seulement vers l'intérieur |
| **Vertical slice** [R] | Les fonctionnalités sont indépendantes et surtout du CRUD ; une slice change d'un bloc | Des règles métier fortes partagées entre fonctionnalités | module | faible à moyen | moyen | Accepter un peu de duplication entre slices |
| **DDD stratégique (bounded context, context map, ACL)** [W, AZ, MS.io] | Deux modèles du même concept se heurtent (par exemple le modèle d'un système externe qui fuit dans le nôtre) | Un seul modèle cohérent | module → distribué | moyen | moyen | Une ACL traduit à la frontière : un adapter et un value object local |
| **Aggregates (DDD tactique)** [W] | Des invariants portent sur plusieurs objets | De simples lignes, sans règle entre objets | fonctionnalité → module | faible | facile | Un root par aggregate ; les autres aggregates sont référencés par leur ID |

Repères pour les aggregates :
- Les objets qui doivent toujours être cohérents entre eux sont dans le même aggregate. Ceux qui peuvent l'être plus tard (eventual consistency) sont des aggregates séparés, reliés par des événements.
- L'objet qui contrôle l'accès est le root.
- Un enfant qui n'a pas de sens sans le root est dans l'aggregate.
- Charger des milliers d'objets pour en changer un veut dire que l'aggregate est trop gros.

## Organiser la logique métier [PoEAA]
| Pattern | Quand l'utiliser | Pas quand | Portée | Coût | Retour arrière | Prérequis |
|---|---|---|---|---|---|---|
| **Transaction Script** | Surtout du CRUD ; chaque requête est une courte procédure | Des règles se répètent d'un script à l'autre et commencent à diverger | fonctionnalité | faible | facile | Aucun |
| **Domain Model** | Des règles et des invariants riches, partagés par beaucoup de cas d'usage | Du CRUD simple : le modèle devient un miroir des tables | module | moyen | moyen | Des aggregates et un Data Mapper ou un ORM (principes de modélisation du skill `data-model`) |
| **Service Layer** | Plusieurs clients (REST, jobs, messages) partagent les mêmes opérations et transactions | Un seul contrôleur appelle un seul repository | application | faible | moyen | La transaction commence et finit au service |
| **Remote Facade + DTO** | Une frontière réseau demande des appels gros grain et un contrat stable | Des appels in-process | fonctionnalité → application | faible | moyen | Le mapping se fait à la frontière ; les entités ne sont jamais exposées |

## Flux et intégration
| Pattern | Quand l'utiliser | Pas quand | Portée | Coût | Retour arrière | Prérequis |
|---|---|---|---|---|---|---|
| **Scheduled job** [R] | Un traitement batch, régulier, dans l'appli | Le traitement doit réagir en quelques secondes, ou tourner sur plusieurs instances sans coordination | fonctionnalité | faible | facile | Un passage idempotent (curseur, marqueur ou clé unique), une taille de batch bornée, l'hypothèse « une seule instance » écrite |
| **In-process events** [R] | Séparer un effet de bord (notifier, tracer) du flux principal, dans un seul déployable | L'effet de bord doit survivre à un plantage, ou atteindre un autre service | module | faible | facile | Choisir synchrone ou asynchrone, et dans la transaction ou après |
| **Transactional outbox** [MS.io, W] | « Enregistrer + publier » doit être atomique vers un broker ou un autre service | Aucun consommateur externe | application → distribué | moyen | moyen | Une table outbox écrite dans la même transaction, un processus relais, des consommateurs at-least-once |
| **Event-driven via broker** [EIP, AZ, W] | Plusieurs services réagissent aux mêmes faits ; couplage faible entre déployables | Un seul déployable ; pas de broker dans la stack | distribué | élevé | difficile | L'exploitation du broker, des versions de schéma, des consommateurs idempotents, une DLQ |
| **Push channel (WebSocket/STOMP, SSE)** [R] | Mises à jour en temps réel du serveur vers le client | Le polling toutes les N secondes suffit | application | moyen | moyen | Authentification à l'ouverture, reconnexion, un contrat de topic ou de canal |

## Intégration et messagerie [EIP, AZ]
Seulement quand un broker ou plusieurs déployables existent (ou sont une raison nommée par la demande). Dans un seul déployable, préférer les in-process events ou un scheduled job.

| Pattern | Problème résolu | Quand l'utiliser | Pas quand | Portée |
|---|---|---|---|---|
| **Point-to-Point Channel / Competing Consumers** [EIP, AZ] | Répartir le travail entre consommateurs | Un message doit être traité une seule fois, et le débit demande plusieurs workers | L'ordre entre tous les messages compte (voir Sequential Convoy) | distribué |
| **Publish-Subscribe Channel** [EIP, AZ] | Annoncer un fait à plusieurs consommateurs indépendants | Les consommateurs évoluent séparément | Un seul destinataire connu : l'appeler | distribué |
| **Queue-Based Load Leveling** [AZ] | Lisser les pics devant un service lent | Une charge forte par moments | L'appelant attend le résultat tout de suite (voir Asynchronous Request-Reply) | distribué |
| **Asynchronous Request-Reply** [AZ] / **Correlation Identifier** [EIP] | Un long traitement côté serveur, avec un front qui reste réactif | Le traitement dure plus que le timeout d'une requête HTTP | Le traitement finit dans la requête | application → distribué |
| **Idempotent Receiver / Idempotent Consumer** [EIP, AZ, MS.io] | Les livraisons en double (at-least-once) | Toujours, avec tout broker ou tout appel en retry | — | fonctionnalité |
| **Dead Letter Channel / Invalid Message Channel** [EIP] | Les messages empoisonnés ou impossibles à livrer | Tout consommateur asynchrone | — | distribué |
| **Content-based Router / Message Filter** [EIP] | Aiguiller selon le contenu du message | Plusieurs handlers par type de message | Un seul handler | distribué |
| **Splitter / Aggregator / Scatter-Gather** [EIP] | Découper un batch ou rassembler des réponses partielles | Fan-out puis fan-in sur des messages | Des collections en mémoire : du code simple | distribué |
| **Message Translator / Canonical Data Model** [EIP] | Des formats différents entre systèmes | 3 systèmes ou plus échangent le même concept | Deux systèmes : un seul traducteur (ACL) | distribué |
| **Claim Check** [EIP, AZ] | De gros payloads surchargent le bus | Des payloads au-delà des limites du broker | De petits messages | distribué |
| **Process Manager** [EIP] | Un aiguillage en plusieurs étapes, avec un état | Comme la saga orchestrée (voir plus bas) | — | distribué |
| **Sequential Convoy** [AZ] / **Resequencer** [EIP] | Garder l'ordre par groupe sans tout bloquer | Les messages d'une même entité doivent rester dans l'ordre | L'ordre ne compte pas | distribué |
| **Wire Tap / Message History** [EIP] | Observer les messages sans changer le flux | Déboguer ou tracer un pipeline | — | distribué |

## Entrée, accès aux données et exploitation [AZ, MS.io]
| Pattern | Quand l'utiliser | Pas quand | Portée | Coût | Retour arrière | Prérequis |
|---|---|---|---|---|---|---|
| **API Gateway / Gateway Routing, Aggregation, Offloading** [AZ, MS.io] | Plusieurs services derrière une seule entrée ; du travail transverse (TLS, authentification) déporté | Un seul déployable sert déjà l'API | distribué | moyen | moyen | Un produit de gateway et son exploitation |
| **Backends for Frontends** [AZ, MS.io] | Des clients aux besoins très différents (mobile et web) | Un seul front | distribué | moyen | moyen | Un back par type de client, tenu par l'équipe de ce client |
| **Cache-Aside** [AZ] | Des données très lues, qui supportent d'être un peu périmées | Les données doivent être fraîches, ou il y a surtout des écritures | fonctionnalité → application | faible à moyen | facile | Une règle d'invalidation et un TTL ; un cache partagé quand plusieurs instances tournent |
| **Materialized View** [AZ] | Une forme de requête que le stockage sert mal, recalculée depuis les données sources | La requête sur la source est assez rapide | fonctionnalité → application | moyen | moyen | Ce qui déclenche le recalcul et le retard accepté, écrits (job ou événement) |
| **Leader Election** [AZ] | Une tâche régulière doit tourner sur une seule instance parmi plusieurs | Une seule instance est déployée (le dire) | application | moyen | facile | Un lock ou un bail dans un stockage partagé |
| **Rate Limiting / Throttling** [AZ] | Protéger une ressource ou un quota externe | Aucune ressource partagée en danger | application | faible à moyen | facile | Un stockage partagé pour les compteurs entre instances |
| **External Configuration Store** [AZ, MS.io] | Une configuration partagée entre déployables, ou changée sans redéployer | Des propriétés par déployable suffisent | application | moyen | facile | Un service de configuration et sa disponibilité |
| **Health Endpoint Monitoring** [AZ, MS.io] | Un orchestrateur ou une supervision doit connaître la liveness et la readiness de l'appli | — | application | faible | facile | Un endpoint de santé (comme celui d'Actuator) |

## Lecture, écriture et état
| Pattern | Quand l'utiliser | Pas quand | Portée | Coût | Retour arrière | Prérequis |
|---|---|---|---|---|---|---|
| **Requête ou DTO propre à la lecture (CQRS léger)** [PoEAA, R] | Un écran a besoin d'une autre forme que le write model | Le write model sert bien la lecture | fonctionnalité | faible | facile | Rien de plus qu'une requête ou une projection dédiée |
| **CQRS complet (read store séparé + projectors)** [AZ, MS.io, W] | Les lectures et les écritures montent en charge ou évoluent séparément ; beaucoup de reporting | « Pour faire propre » ; aucun SLA sur le retard accepté entre écriture et lecture | application | élevé | difficile | Des projections avec points de reprise et un moyen de les reconstruire, l'eventual consistency gérée (read-your-writes) |
| **Event sourcing** [AZ, MS.io, W] | Un historique complet et le rejeu sont des besoins métier ; l'état est l'historique | L'historique peut être une table de journal | application | très élevé | **très difficile** (l'historique devient la source de vérité) | Un stockage append-only, un contrôle de concurrence optimiste par stream, des versions d'événements dès le premier jour, des snapshots |
| **Saga : orchestration** [MS.io, AZ, W] | Une transaction métier en plusieurs étapes, sur plusieurs services, demande un suivi explicite et des compensations | Une seule base : une transaction locale | distribué | élevé | difficile | Des étapes idempotentes, des compensations dans l'ordre inverse, un timeout par étape, un correlation ID |
| **Saga : chorégraphie** [MS.io, AZ, W] | Comme l'orchestration, avec des équipes peu liées et des services qui évoluent séparément | Il faut une vue centrale ; plus dure à suivre | distribué | élevé | difficile | Un broker durable, un saga log, des handlers idempotents |
| **Moteur de workflow durable** (comme Temporal) [W] | Des processus longs (des heures à des mois) qui doivent reprendre après une panne, ou des timeouts avec une personne dans la boucle | Du CRUD simple, une requête/réponse sans état, de simples data pipelines, du streaming | distribué | très élevé | difficile (les versions, pendant que des exécutions tournent) | Un code de workflow déterministe, des activités idempotentes, des timeouts et un classement des erreurs |

Compensation d'une saga :
- Une étape jamais commencée n'a rien à compenser.
- Une étape finie lance sa compensation.
- Une compensation qui échoue suit : retry → DLQ → alerte pour une personne.
- Si le résultat de l'étape n'existe plus, la compensation compte comme réussie.

## Distribution et résistance aux pannes
| Pattern | Quand l'utiliser | Pas quand | Portée | Coût | Retour arrière | Prérequis |
|---|---|---|---|---|---|---|
| **Microservices** (par capacité métier ou sous-domaine) [MS.io, W] | Un déploiement, une montée en charge ou une responsabilité séparés sont un besoin prouvé | L'équipe est petite et le domaine bouge encore. Préférer d'abord un modular monolith | distribué | très élevé | difficile | Une base par service, des contrats d'API ou d'événements, de l'observabilité, une plateforme d'exploitation |
| **Strangler fig** [AZ, MS.io] | Migrer un système legacy morceau par morceau | Un projet neuf | distribué | moyen | facile (l'étape d'aiguillage peut être annulée) | Un proxy d'aiguillage et des contrôles que l'ancien et le nouveau donnent le même résultat |
| **Timeouts + retry borné, avec backoff** [AZ Retry] | Tout appel sortant (client HTTP) | Des appels non idempotents, sans clé d'idempotence | fonctionnalité | faible | facile | Un classement des erreurs (passagères ou définitives) |
| **Circuit breaker / bulkhead** [AZ, MS.io] | Une dépendance lente peut épuiser les threads ou faire tomber les autres en cascade | Une seule dépendance interne, fiable | fonctionnalité → application | faible à moyen | facile | Une bibliothèque (pas dans toutes les stacks : vérifier le projet) et un fallback |

## Chaînes problème → pattern [MS.io, AZ]
Chaque pattern ci-dessous crée le problème que le suivant résout. Descendre d'un cran dans une chaîne seulement quand la demande ou le code montrent ce problème.
- Architecture en microservices → **Database per Service** → une transaction couvre plusieurs services → **Saga**, bâtie sur **Compensating Transaction** [AZ] ; une requête couvre plusieurs services → **API Composition** ou **CQRS**.
- **Domain event** → l'écriture en base et la publication du message doivent être atomiques → **Transactional outbox**, relayée par **Polling publisher** ou **Transaction log tailing**.
- **Messagerie** (livraison at-least-once) → des doublons → **Idempotent Consumer**.
- **Retry** → une panne qui dure → l'associer à un **Circuit Breaker** [AZ].
- **Queue-Based Load Leveling** → la file grossit → **Competing Consumers** [AZ].
- **Scheduled job** sur plusieurs instances → des passages en double → **Leader Election** ou un lock partagé [R].

## Mauvaises dépendances et corrections
| Signe | Correction |
|---|---|
| Un cas d'usage ou un service importe un adapter concret | Dépendre d'un port ou d'une interface |
| Deux aggregates s'importent l'un l'autre | Les référencer par ID, ou les synchroniser par un domain event |
| Un repository orchestre du comportement | Un repository ne fait que persister ; l'orchestration va dans le service |
| De la logique métier dans les contrôleurs | Le contrôleur lit la requête, appelle le service et mappe la réponse |
| Un modèle externe fuit dans le métier | Ajouter une ACL avec un value object local |
