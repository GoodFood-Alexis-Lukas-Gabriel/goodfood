# Structures de données en mémoire : grille de décision

Grille lue par le skill `data-structures`. C'est un conseil général, jamais la pratique d'un projet (règles communes, partie 3). Sans langage précis. Ce qui est rangé en base (tables, colonnes, index) est dans les principes de modélisation du skill `data-model`.

Référentiels (cités par partie ou par ligne) :
- **[CLRS]** les manuels d'algorithmique classiques, pour les structures de base et leurs complexités.
- **[CPA]** CP-Algorithms (cp-algorithms.com), partie « Data Structures » : Minimum Stack / Minimum Queue, Sparse Table, Disjoint Set Union, Fenwick Tree, Sqrt Decomposition, Segment Tree, Treap, Randomized Heap. Pensé pour la programmation de concours : s'en servir comme d'une encyclopédie, pas comme d'un choix par défaut.
- **[DDIA]** Kleppmann, *Designing Data-Intensive Applications* (moteurs de stockage B-tree et LSM-tree), pour comprendre ce que la base fait déjà.
- **[DoD]** Richard Fabian, *Data-Oriented Design* (dataorienteddesign.com/dodbook) : tables, transforms, existence-based processing, hot/cold separation, dirty bits, joins as intersections, structure of arrays. Le livre décrit des techniques, pas un catalogue de patterns nommés.
- **[GPP]** Robert Nystrom, *Game Programming Patterns*, patterns d'optimisation : Data Locality, Dirty Flag, Object Pool, Spatial Partition.

Les complexités sont des cas moyens ; `n` = nombre d'éléments, `k` = nombre de résultats voulus. Un coût amorti est marqué `am.`.

## Grille [CLRS]
| Structure | Opérations principales qu'elle sert | Accès / recherche | Ajout / suppression | Ordre gardé | Mémoire | Quand l'utiliser | Pas quand | Forme native (courante) |
|---|---|---|---|---|---|---|---|---|
| **Array / dynamic list** | Accès par index, ajout à la fin, parcours complet, tri | O(1) par index ; O(n) en recherche ; O(log n) si trié | O(1) am. à la fin ; O(n) au milieu | ordre d'ajout | compacte | Choix par défaut pour une suite ; petit n (≤ 10³), quelle que soit l'opération | Beaucoup de tests d'appartenance ou de lookups par clé sur un grand n | array, list, vector |
| **Linked list** | Ajout ou retrait à un nœud connu, splice | O(n) | O(1) à un nœud connu | ordre d'ajout | élevée (pointeurs) | Beaucoup de splices, avec les nœuds gardés en main | Presque toujours battue par un array (localité en mémoire) | linked list |
| **Set (hash)** | Appartenance, dedup | O(1) | O(1) | aucun (ordre d'ajout dans certains langages) | moyenne | « Ai-je déjà vu X ? », valeurs distinctes | Il faut un ordre ou des plages | set |
| **Map / hash table** | Lookup par clé, regroupement par clé, comptage par clé | O(1) | O(1) | aucun (ordre d'ajout dans certains langages) | moyenne | Regrouper, compter, indexer une liste par id | Requêtes par plage, parcours trié | map, dict, object |
| **Ordered tree (balanced BST, sorted map/set)** | Parcours trié, requêtes par plage, floor/ceiling, min/max avec mises à jour | O(log n) | O(log n) | trié par clé | moyenne à élevée | Les données doivent rester triées pendant qu'elles changent ; fenêtres de temps | Trié une fois puis seulement lu : trier un array | tree map/set, conteneurs triés |
| **Heap / priority queue** | Retirer le min ou le max encore et encore ; top-k sur un flux | O(1) pour peek ; O(log n) pour pop | O(log n) | partiel seulement | compacte | Top-k d'un grand n (O(n log k)) ; traiter par priorité | Il faut tout l'ordre trié, ou n est petit (le tri est plus simple) | priority queue, heapq |
| **Queue (FIFO)** | Traiter dans l'ordre d'arrivée | O(1) aux bouts | O(1) | ordre d'arrivée | compacte | Files de travail, BFS, buffering | La priorité compte (heap) | queue, deque |
| **Deque** | Push/pop aux deux bouts ; sliding windows | O(1) aux bouts | O(1) aux bouts | ordre d'arrivée | compacte | Agrégats sur une sliding window, undo avec une limite | Accès au hasard au milieu | deque |
| **Stack (LIFO)** | Dernier arrivé, premier sorti | O(1) au sommet | O(1) | ordre d'arrivée inversé | compacte | Imbrications, backtracking, undo, DFS | — | array ou list utilisé comme stack |
| **Graph (adjacency list / map)** | Voisins, chemins, accessibilité, cycles, ordre des dépendances | O(degré) pour les voisins | O(1) par arête | aucun | O(V + E) | Des liens entre entités qui ne forment pas un tree (dépendances, réseaux) | Un tree ou un simple id de parent suffit | map `nœud → voisins` ; une bibliothèque de graphes pour les algorithmes |
| **Trie (prefix tree)** | Recherche par préfixe, autocomplétion | O(longueur de la clé) | O(longueur) | ordre lexicographique | élevée | Beaucoup de recherches par préfixe sur un grand vocabulaire | Peu de recherches : filtrer un array trié | bibliothèque ou fait main |
| **Inverted index** | Recherche full-text ou par tag : terme → éléments | O(1) par terme + fusion | O(termes par élément) | aucun | élevée | Chercher par mots ou tags parmi beaucoup d'éléments | La recherche revient à la base, ou à un moteur de recherche déjà là | map `terme → set d'ids` ; un moteur de recherche |
| **LRU cache** | Mémoïsation bornée des résultats récents | O(1) | O(1) | récence | bornée | Des lookups coûteux qui se répètent sur les mêmes valeurs ; la mémoire doit rester bornée | Les données doivent être fraîches, ou partagées entre instances (prendre un cache partagé) | linked hash map, bibliothèques de cache |
| **Bitset / bitmap** | Appartenance dense sur une petite plage d'entiers ; ensembles de flags ; opérations d'ensemble rapides | O(1) | O(1) | par index | très compacte (n/8 octets) | Flags, permissions, ids denses | Des ids épars sur une très grande plage | bitset, bit flags, masques d'entiers |
| **Bloom filter** | Dire « sûrement absent » avant un lookup coûteux, de façon probabiliste | O(nombre de hashs) | O(nombre de hashs) ; pas de suppression | aucun | très compacte | Éviter des lookups coûteux de clés absentes sur de grands ensembles ; quelques faux positifs acceptés | Aucun faux positif accepté ; il faut supprimer | bibliothèque |

## Structures spécialisées [CPA, DDIA]
Ne les prendre que quand le profil nomme la requête qu'elles servent, et qu'une structure plus simple est mesurée ou calculée trop lente.

| Structure | Sert à | Requête / mise à jour | Quand l'utiliser | Pas quand |
|---|---|---|---|---|
| **Disjoint Set Union (union-find)** [CPA] | « A et B sont-ils reliés ? », fusionner des groupes | ≈ O(1) am. (inverse d'Ackermann) | Des groupes qui se forment au fil de l'eau (composantes connexes, doublons fusionnés de proche en proche) | Les groupes ne fusionnent jamais : une map `élément → groupe` |
| **Fenwick tree (binary indexed tree)** [CPA] | Sommes de préfixes avec mises à jour d'un point | O(log n) / O(log n) | Des totaux ou des comptes cumulés qui changent souvent | Totaux calculés une fois : un seul passage |
| **Segment tree** [CPA] | Requêtes par plage (somme, min, max) avec mises à jour, y compris par plage | O(log n) / O(log n) | Beaucoup de requêtes par plage mêlées à des mises à jour | Données fixes : sommes de préfixes ou sparse table |
| **Sparse table** [CPA] | Min ou max d'une plage sur des données fixes | O(1) / pas de mise à jour ; O(n log n) à construire | Beaucoup de requêtes de min sur une plage, données qui ne changent jamais | La moindre mise à jour |
| **Minimum stack / minimum queue** [CPA] | Min ou max d'une sliding window | O(1) am. | Extrêmes d'une sliding window | Plages quelconques : segment tree |
| **Treap / variantes de balanced BST** [CPA] | Ordered set avec split/merge, statistiques d'ordre | O(log n) | k-ième élément, rang, sur des données qui changent | La sorted map du langage suffit |
| **B-tree** [DDIA] | Index ordonné sur disque : lookup d'un point et d'une plage | O(log n) lectures de pages | Comprendre un index de base relationnelle (la plupart des index) | En construire un soi-même : la base le fait |
| **LSM-tree** [DDIA] | Stockage taillé pour beaucoup d'écritures : écritures bufferisées, triées, fusionnées | Écritures rapides, une lecture regarde plusieurs runs | Comprendre un stockage taillé pour l'écriture (log, time-series, key-value) | Les structures dans l'application |

## Rangement des données en mémoire [DoD, GPP]
Dans un runtime managé (JVM, JavaScript), le rangement ne compte que dans les hot loops sur un grand `n`. Donner la mesure ou le volume calculé avant d'en proposer un.

| Technique | Ce qu'elle fait | Quand l'utiliser | Pas quand |
|---|---|---|---|
| **Data Locality** [GPP] / contiguous processing [DoD] | Garder côte à côte en mémoire les données traitées ensemble, dans l'ordre du traitement | Une hot loop sur beaucoup d'éléments suit des références | Petit `n`, travail limité par les I/O |
| **Structure of arrays** [DoD] | Un array par champ au lieu d'un array d'objets | Une boucle lit peu de champs de beaucoup d'enregistrements | Les enregistrements servent toujours en entier |
| **Hot/cold separation** [DoD] | Séparer les champs souvent lus de ceux rarement lus | Des enregistrements larges dont les hot loops touchent peu de champs | Des enregistrements étroits |
| **Existence-based processing** [DoD] | Une collection par état au lieu d'un booléen sur chaque élément | Des boucles qui sautent la plupart des éléments à cause d'un flag | Un flag lu une seule fois par élément |
| **Sorted table + binary search** [DoD] | Trier une fois, chercher en O(log n) | Des données surtout lues, des lookups par plage | Beaucoup d'ajouts : ordered tree |
| **Joins as intersections** [DoD] | Réunir deux tables par sorted merge ou par lookup, au lieu de boucles imbriquées | Associer deux grandes collections en mémoire | La base peut faire la jointure |
| **Dirty Flag** [GPP, DoD] | Recalculer une donnée calculée seulement quand ses entrées ont changé | Une valeur calculée coûteuse, lue plus souvent que ses entrées ne changent | Pas coûteuse à recalculer ; facile d'oublier de poser le flag |
| **Object Pool** [GPP] | Réutiliser des instances au lieu d'en allouer | L'allocation ou le GC mesurés comme le goulot | Une charge web normale : l'allocateur est assez rapide |
| **Spatial Partition** [GPP] | Indexer les objets par position (grid, quadtree) | Des requêtes nearest-neighbour ou « ce qui est près de X » sur beaucoup de points | Peu d'objets ; la base a un index spatial |

## Opération courante → premier choix
| Opération principale | Premier choix | Passer à mieux seulement si |
|---|---|---|
| Regrouper des éléments par clé | Map `clé → liste` | Les groupes doivent rester triés : ordered map |
| Compter des occurrences | Map `clé → compte` | Top-k sur un grand n : ajouter un heap de taille k |
| Top-k de n éléments | Trier et garder k quand n est petit ou les données déjà triées ; un heap de taille k pour un grand n ou un flux | Les données sont en base : laisser la requête trier et limiter |
| Valeurs distinctes / dedup | Set | L'ordre d'ajout doit être gardé : ordered/linked set |
| Événements par session, dans l'ordre du temps | Map `session → liste`, chaque liste triée une fois par timestamp | Les événements arrivent dans le désordre pendant la lecture : un ordered tree par session |
| Sliding window de temps | Deque | Requêtes par plage sur des fenêtres quelconques : ordered tree |
| Lookup par id dans une liste lue une fois | Map construite une fois depuis la liste | — |
| Appartenance à une petite enum fixe | Enum set / bitset | — |
| Requête par plage sur un set trié qui change | Ordered tree | — |
| Ordre des dépendances | Graph + topological sort | — |

## Avant de changer de structure
1. **Nommer l'opération principale et sa fréquence.** Un seul passage sur les données n'est pas un « lookup fréquent ».
2. **Donner n.** Pour n ≤ 10³, la structure la plus simple gagne, quoi que dise le tableau des complexités.
3. **Où le travail doit-il se faire ?** Si les données viennent d'une base et que l'opération est un filtre, un tri, une limite ou un regroupement, la requête le fait en général avec l'index existant. Le passer en mémoire charge tout l'ensemble.
4. **Mémoire.** Donner la limite : n × taille d'un élément, par requête ou par passage d'une tâche. Accumuler en mémoire sans limite demande un plafond ou un stream.
5. **Juste avant rapide.** Un résultat faux (mauvaise clé de tri, mauvais tie-break, tri fait avant l'agrégation) se corrige dans la logique, pas en changeant de structure.
