# Principes de modélisation des données (sans moteur de base précis)

Principes lus par le skill `data-model`. C'est un conseil général, jamais la pratique d'un projet (règles communes, partie 3).

Référentiels (cités par les codes ci-dessous) :
- **[W]** le skill de la communauté `postgresql-table-design` (wshobson/agents), sans la syntaxe propre à PostgreSQL : entités, normalisation, contraintes, index, évolution.
- **[PoEAA]** Martin Fowler, *Patterns of Enterprise Application Architecture* : comment le code atteint les données (partie « Patterns de persistance »).
- **[DDIA]** Kleppmann et Riccomini, *Designing Data-Intensive Applications* (2ᵉ éd.) : les compromis derrière le stockage, la réplication, le partitionnement, les transactions et les données calculées (partie « Architecture des données »).
- **[AZ]** les patterns de données d'Azure Architecture Center (Materialized View, Index Table, Sharding, Cache-Aside), détaillés dans la grille d'architecture du skill `tradeoffs`.

## Entités et identité
- Décider l'identité clairement : une surrogate key, ou une natural key avec une contrainte d'unicité.
- Prendre des identifiants uniques partout ou opaques (UUID) seulement quand ils sont montrés à l'extérieur, fusionnés entre systèmes, ou créés à plusieurs endroits à la fois.
- Une entité de référence a une clé primaire. Une simple ligne d'événement ou de journal peut s'en passer.

## Normalisation
- Normaliser d'abord jusqu'à la 3ᵉ forme normale, pour éviter les incohérences à la mise à jour.
- Dénormaliser seulement pour un problème de lecture mesuré, et nommer la mesure.
- Une liste qui est une relation devient une junction table, pas un array rangé dans une colonne.
- Un champ semi-structuré (JSON) ne garde que des attributs facultatifs ou variables. Les relations centrales restent en tables, et même un champ souple est validé.

## Les invariants en contraintes
| Invariant | Contrainte |
|---|---|
| La valeur est toujours là | NOT NULL, plus un DEFAULT pour la valeur courante |
| La valeur est unique | UNIQUE. Le comportement des valeurs absentes (NULL) sous UNIQUE change d'un moteur à l'autre : le décider clairement |
| Règle sur une seule ligne (montant > 0, statut dans une liste) | CHECK. Un NULL passe un CHECK : l'associer à NOT NULL |
| Lien vers une autre entité | Clé étrangère, avec un ON DELETE / ON UPDATE explicite (CASCADE, RESTRICT, SET NULL). C'est une décision sur la vie des données et sur qui les possède |
| Pas de périodes qui se chevauchent (réservations, validité) | Une contrainte d'exclusion si le moteur en a une, sinon un guard dans l'application, documenté |
| Références circulaires | Contrôle des contraintes reporté au commit |

Quand la contrainte vit seulement dans l'application, le dire : un autre programme qui écrit dans la base peut la contourner.

## Le sens des valeurs
- L'argent prend un type décimal exact, jamais un flottant.
- L'heure d'un événement porte son fuseau, ou est rangée en UTC avec la règle écrite.
- Un booléen est NOT NULL, sauf si le troisième état (inconnu) a un sens.
- Une liste fermée et stable peut être une enum. Des valeurs métier qui évoluent deviennent une lookup table ou un texte validé.
- Un intervalle suit toujours la même règle de bornes, par défaut début compris et fin exclue `[début, fin)`.

## Chemins d'accès et index
- Indexer les chemins d'accès vraiment utilisés par les requêtes : filtres, tris, colonnes de jointure et clés étrangères. Vérifier si le moteur indexe les clés étrangères tout seul.
- Dans un index sur plusieurs colonnes, l'ordre compte, en partant de la gauche : commencer par la colonne la plus sélective, ou par les colonnes comparées par égalité.
- Un partial index convient à un sous-ensemble très lu, un index sur expression à un filtre calculé, un covering index à un chemin en lecture seule.
- Une table où l'on insère beaucoup garde le moins d'index possible, car chaque index ralentit les écritures.
- Un upsert ou une écriture idempotente a besoin d'une clé d'unicité sur la cible du conflit.

## Formes de charge
- Beaucoup de mises à jour : séparer les colonnes souvent modifiées des autres.
- Gros volume de données append-only : penser au partitionnement seulement pour de très grosses tables (de l'ordre de 100 millions de lignes) dont les requêtes filtrent sur la clé de partition. Le partitionnement limite l'unicité sur toute la table.
- Les données qui font foi et celles qu'on peut reconstruire (caches, agrégats, tables de staging) n'ont pas les mêmes besoins de durabilité et de reprise : dire lesquelles sont lesquelles.
- Une donnée calculée a trois façons de vivre : calculée à la lecture, rangée déjà calculée, ou rangée en lignes recalculées par un job. Dans chaque cas, dire à quel point elle est à jour et comment on la recalcule.

## Faire évoluer le schéma sans risque (risques des migrations)
- Ajouter une colonne obligatoire à une grosse table peut réécrire la table ou demander une valeur par défaut. Une valeur par défaut fixe coûte moins cher.
- Créer un index peut bloquer les écritures, sauf si le moteur sait le créer sans blocage, ce qui ne marche parfois pas dans une transaction.
- Supprimer les contraintes et ce qui en dépend avant les colonnes. Ordonner le déploiement pour que l'ancien code marche encore pendant le changement (expand, puis migrate, puis contract).
- Selon le moteur, un changement de schéma est transactionnel ou non. S'il ne l'est pas, une migration qui échoue peut laisser un état à moitié fait.
- Quand l'ORM met le schéma à jour tout seul (du genre `ddl-auto`), les nouvelles contraintes et les contrôles d'enum peuvent ne pas s'appliquer aux bases existantes. Vérifier le réglage du projet.

## Patterns de persistance [PoEAA]
| Pattern | Ce qu'il fait | Convient à | Attention |
|---|---|---|---|
| **Repository** | Un accès à un aggregate comme à une collection | Du code métier qui ne doit pas écrire de requêtes | Une deuxième couche de repository par-dessus celle du framework |
| **Data Mapper** | Fait passer les données entre objets et tables, chacun indépendant de l'autre | Un modèle métier riche | Le mapping qui dérive entre l'objet et le schéma |
| **Active Record** | L'objet porte une ligne et sa sauvegarde | Du CRUD simple, en style Transaction Script | La logique métier liée à la forme de la table |
| **Table / Row Data Gateway** | Un objet par table (ou par ligne) qui porte le SQL | Les rapports, les accès par lots, un schéma legacy | Des règles métier qui glissent dans la gateway |
| **Unit of Work** | Suit les objets modifiés et les écrit au commit | Plusieurs écritures dans une même transaction métier | Des changements flushés implicitement au commit, ou jamais s'ils sont faits hors de la transaction |
| **Identity Map** | Charge chaque ligne une seule fois par unit of work | Un même objet pour une même ligne dans une transaction | Des données périmées dans une longue transaction |
| **Lazy Load** | Charge les liens au premier accès | De grands graphes rarement lus en entier | Les requêtes N+1 ; un accès hors de la transaction échoue |
| **Query Object** | Une requête construite comme un objet (critères, spécification) | Des filtres variables | Une requête montée en collant du texte, ouverte à l'injection : n'accepter que des morceaux d'une liste connue |
| **Single / Class / Concrete Table Inheritance** | Trois façons de ranger une hiérarchie de classes | Une seule table : peu de colonnes propres aux sous-types ; une table par classe : beaucoup ; une table par classe concrète : pas de requête sur tous les sous-types | Changer de façon plus tard demande une migration des données |
| **Embedded Value / Serialized LOB** | Un value object rangé en colonnes de son propriétaire, ou un graphe sérialisé dans un champ (JSON) | Les value objects ; des attributs facultatifs et variables | Chercher à l'intérieur d'un champ sérialisé |
| **Optimistic / Pessimistic Offline Lock** | Repérer (colonne de version) ou empêcher (lock) des modifications en même temps, sur plusieurs requêtes | Optimiste : conflits rares ; pessimiste : conflits coûteux et fréquents | Des lost updates quand aucun des deux ne protège un read-modify-write |

## Architecture des données [DDIA]
Ces compromis disent si un changement de données reste local ou devient une question d'architecture. Tout ce qui dépasse une seule base est une décision de structure (voir « Monter en portée » dans le skill `tradeoffs`).

| Sujet | Question à trancher | Par défaut, pour une seule base relationnelle |
|---|---|---|
| **Transactions et isolation** | Quelle anomalie peut arriver : lost update, write skew, phantom ? | Connaître l'isolation par défaut du moteur (`NON VÉRIFIÉ` tant que ce n'est pas vérifié). Protéger un read-modify-write par une colonne de version, un lock ou une contrainte |
| **Données calculées** | Font-elles foi, ou peut-on les reconstruire ? À quel point doivent-elles être à jour ? | Les recalculer depuis les lignes sources (batch job ou vue) ; dire à quel point elles sont à jour et comment on les reconstruit |
| **Réplication** | Un lecteur peut-il voir une donnée périmée juste après une écriture (read-your-writes, monotonic reads) ? | Un seul primary : pas de problème. Avec des replicas, envoyer les lectures de l'utilisateur sur ses propres données vers le primary |
| **Partitionnement / sharding** | Une seule clé répartit-elle la charge en gardant ensemble les lignes liées ? | Pas utile avant un volume mesuré (voir « Formes de charge ») |
| **Évolution du schéma et du format** | L'ancien et le nouveau code peuvent-ils lire les données l'un de l'autre pendant un rolling deploy ? | Des changements par ajout ; expand, migrate, contract |
| **Batch ou stream** | Les résultats doivent-ils changer en quelques secondes, ou un passage régulier suffit-il ? | Un job régulier, sauf si la demande donne un délai |
