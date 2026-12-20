# Règles communes du plugin `code`

Les 9 skills du plugin renvoient ici au lieu de répéter ces règles. Trois parties :
1. [Red flags](#1-red-flags) : les signes qu'un travail part dans la mauvaise direction.
2. [Écrire un compte rendu](#2-écrire-un-compte-rendu) : la règle de longueur.
3. [Citer](#3-citer) : les deux niveaux de source, le poids d'une source, l'option 0, les étiquettes, le format d'une citation, les conventions écrites du projet.

## 1. Red flags

Un red flag est un signe que la conception ou la correction part dans la mauvaise direction.

**Règle :** quand un red flag tient, écrire une ligne `RFn : <justification>` qui cite une contrainte de la demande, une norme, un chiffre mesuré ou une ligne de code (format en partie 3). Sans justification solide, changer de direction (colonne « Sinon »), ne jamais forcer. Ne citer un red flag dans un compte rendu que s'il se déclenche.

**Nouveau red flag :** seulement par le skill `learning:capture`, proposé avec ses preuves et écrit après mon accord.

**Red flags de méthode :** RF1 (affirmation sans preuve), RF2 (décision prise à ma place), RF3 (contenu hors demande), RF8 (étape sautée parce que « évidente »), RF9 (exigence réduite en silence), RF10 (s'acharner), RF11 (pistes reprises sans les discuter) et RF12 (me faire tester ce qui se vérifie seul) valent partout, avec ou sans skill. Ce fichier définit en plus ceux propres au code (RF4 à RF7 et RF13).

| # | Red flag | Justification demandée | Sinon |
|---|---|---|---|
| RF4 | **Mécanisme plus lourd que le besoin** : une abstraction sans deuxième appelant, un pattern là où « pas de pattern » suffit, un broker, un lock, un cache ou du CQRS « au cas où ça grossit », 15 cas de test pour un petit changement, un helper pour deux appels d'une ligne, une montée en charge que la demande ne cite pas (optimisation prématurée), un changement qui force des retouches dans des modules sans rapport (couplage fort) | Une raison nommée, venue de la demande ou du code (volume, déploiement séparé, audit, latence) ; pour une fonction qui en enveloppe une autre, le critère de `shared/lisibilite.md` | Prendre la marche la plus basse de l'échelle de suffisance (`standards`) ; remettre le reste à plus tard, avec ce qui le déclencherait |
| RF5 | **Options non argumentées** : une seule option sans une ligne qui dit pourquoi, une convention existante rejetée sans contrainte, une convention réutilisée alors qu'elle ne colle pas, l'élément que la demande dit insuffisant réutilisé comme « modèle », des options listées « pour être complet », un mécanisme voisin pour le même besoin (un autre service, un autre endpoint) non réutilisé, ou le même besoin résolu de deux façons dans un seul changement. Noms connus : Golden Hammer (un pattern mis partout), Not-Invented-Here (la solution existante écartée sans contrainte), analysis paralysis | L'option 0 (partie 3) en premier, avec son précédent, puis soit les autres options crédibles, soit la contrainte qui les écarte ; dans le code, la forme du voisin, ou un commentaire sur la ligne qui dit pourquoi celle-ci diffère | Lister au moins deux options crédibles, ou dire en une ligne pourquoi il n'y en a qu'une ; une option existante rejetée reste listée ; dans le code, s'aligner sur le voisin |
| RF6 | **Valeur ou règle ajustée à l'exemple** : une constante ou un seuil réglé à la main jusqu'à ce que le cas signalé passe, un cas spécial pour les données signalées, un nombre magique | D'où vient la valeur (norme, spec, donnée mesurée, référence nommée) et pourquoi elle vaut au-delà du cas signalé | Corriger toute la classe de cas : comparer des approches qui n'ont pas besoin d'une valeur réglée à la main |
| RF7 | **Résultat visible contrôlé seulement par des assertions** : le changement crée ou modifie un document produit (PDF, image, mail, export, rapport). Ne vaut pas quand rien de visible n'est produit | Un test unitaire avec mocks qui produit le document comme le font les tests d'aperçu du projet (trouvés en lisant le code) et l'écrit dans le dossier d'aperçu du projet ; son chemin m'est donné, et je juge le résultat en plus des assertions | Ajouter ce test avant de dire le changement vérifié |
| RF13 | **Valeur en dur** : un chemin, un nom de fichier, un nombre ou un texte qui porte un sens, écrit tel quel dans le code, un réglage ou un commentaire, ou proposé ainsi dans le chat sans le signaler (« pointer vers `docs/codes-erreur.md` », « chercher dans `scripts/` ») | Pourquoi cette valeur ne changera pour aucune machine ni aucun utilisateur (une norme, une constante du langage), citée | En faire une variable ou un réglage avec un nom qui dit son intention (par exemple `REFERENTIEL_CODES`), lu à un seul endroit ; une proposition qui garde une valeur en dur le dit et donne la version réglable à côté |

## 2. Écrire un compte rendu

- **Lisible sans la conversation.** Des phrases simples ; un nom interne (classe, méthode) est expliqué une fois. Dire ce qui a été fait, ce que ça prouve et ce que ça ne prouve pas.
- **Un code vient après son sens.** Un code court (une étiquette, un verdict, un numéro de red flag) vient entre parenthèses après la phrase qui dit ce qu'il veut dire ici, jamais seul. Exemple : « Le volume vient des données de test, pas de la prod (`NON VÉRIFIÉ` : compter les lignes en prod) ».
- **Longueur : une règle de qualité, sans plafond.** Pas d'objectif en mots ou en lignes, et pas de compte de mots donné. Rien de répété ; aucune section remplie pour la forme (une section d'une ligne qui prouve qu'un contrôle a été fait, comme `Pas déclenché : migration, parce que …`, reste) ; pas de code recopié, sauf les quelques lignes qui prouvent ce qu'on montre, citées ; chaque section sert une décision ou une preuve.
- **Condensé.** Quand un skill demande un point condensé, donner l'essentiel en quelques mots, sans le détail.

## 3. Citer

Quand la séance a un projet, le skill lit lui-même le code dont il a besoin et cite ce qu'il a lu.

### Deux niveaux de source

| Niveau | Source | Poids par défaut |
|---|---|---|
| **Projet** | Le dépôt : son `CLAUDE.md` et ses choix notés, son code, ses tests, ses tests d'architecture, ses règles de lint, ses ADR, sa doc, les habitudes vues dans son code | Fort |
| **Général** | Les patterns généraux, les livres, les skills de la communauté, résumés dans les grilles de ce plugin (le dossier `references/` du skill qui les lit) | Plus faible |

Ne jamais présenter un conseil général comme la pratique du projet.

### Le poids d'un pattern ou d'une convention : la source citée le dit

| Source citée | Poids |
|---|---|
| Le `CLAUDE.md` du projet ou ses choix notés ; une règle que le code impose (test d'architecture, règle de lint, classe de base) ; un README ou un ADR du projet | Convention déclarée. Noter le code qui la contredit |
| Des lignes de code | Habitude vue : donner le nombre d'occurrences et leurs citations, ligne comprise |
| Une ligne ou une section d'une grille de ce plugin | Conseil général, jamais la pratique du projet. Sa preuve est la grille lue, pas le livre ou le site qu'elle résume ; la fiche peut nommer ce livre : `général (GoF)` |

Une habitude vue 3 fois ou plus dans le projet, ou imposée (test, règle de lint, classe de base, README ou ADR), sert de tie-break entre deux options. Une habitude vue une ou deux fois est un précédent à peser, pas un tie-break.

### Option 0

L'option 0 est le plus petit changement crédible qui réutilise le pattern existant du projet (l'existant plus une petite extension). Elle vient toujours en premier et se compare à égalité avec les autres. Une habitude vue dans le code est une possibilité, pas une obligation : elle part avec un avantage (cohérence, moins de travail d'intégration, effets plus limités) et n'est pas gardée quand les contraintes de la demande montrent qu'elle ne colle plus.

### Comment on sait une affirmation : les étiquettes

Une affirmation se prouve par sa citation. Une étiquette s'ajoute seulement quand la citation ne suffit pas.

| Cas | Forme |
|---|---|
| Code lu | la citation seule |
| Doc lue (README, ADR, `CLAUDE.md`, la demande) | la citation seule |
| Valeur calculée à partir du code | la citation + `CALCULÉ` |
| Déduction | `DÉDUIT` + ce dont c'est déduit |
| Vérifiable, pas vérifié | `NON VÉRIFIÉ` + comment le vérifier |
| Pas vérifiable ici | `INCONNU` + qui peut répondre |

- **Une citation ne couvre que ce que dit sa ligne.** Une affirmation qui va plus loin (une déduction, un effet à l'exécution) est `DÉDUIT`, même avec une citation. Un nom, un dossier ou un schéma est `DÉDUIT` tant que le code qui les relie n'est pas cité.
- **Un autre dépôt.** Un dépôt du même espace de travail peut se lire : une affirmation sur lui est `NON VÉRIFIÉ` tant qu'il n'est pas lu, et mieux vaut le lire pour le citer. Du code hors de portée (appli mobile, client externe) est `INCONNU`, avec qui peut répondre.
- Ne rien trouver n'est pas une preuve d'absence : dire ce qui a été cherché.

### Format d'une citation

`chemin/depuis/la/racine/paquet/Classe#membre (l.x-y)`. Partout où un skill dit « une citation » ou « une ligne de code », c'est ce format.
- Le chemin part du paquet racine (back) ou de `src/` (front). `#` sépare la classe ou le composant de son membre (méthode, champ, fonction, constante).
- La ligne ou la plage est obligatoire, et c'est une ligne vraiment lue (fichier ouvert, ou rendue par une recherche avec son numéro). Le symbole est le repère et la ligne un indice : quand la ligne a bougé, le symbole retrouve le code.
- Quand le travail couvre plusieurs dépôts, la citation commence par le dépôt.
- Un fichier sans symboles (YAML, migration SQL, traductions, longue configuration) : la clé ou la section la plus proche, ligne toujours obligatoire.

Exemples : `service/invoice/impl/InvoiceServiceImpl#issue (l.88-95)` · `admin-front: pages/orders/OrderList#columns (l.40-58)` · `application.yml#spring.mail.host (l.18)` · `V7__add_currency_to_invoice.sql#ALTER TABLE invoice (l.3)`.

### Fiche d'un pattern (une ligne chacune)

`pattern | quand il s'applique | source citée (avec le nombre d'occurrences pour du code) | niveau | étiquette`

La case étiquette porte `—` quand les citations suffisent. Une fiche tirée d'une ligne de grille porte aussi la `portée · coût · retour arrière` de cette ligne, pour que les étapes suivantes comparent les options sans rouvrir la grille.

Exemple : `interface de service + implémentation | tout nouveau service | imposé par archunit/ServiceRulesTest#servicesHaveAnInterface (l.21) ; 9 services la suivent | projet | —`

### Les conventions écrites du projet

- **Les lire avant le code.** Parmi les choix notés du projet (tableau du poids ci-dessus), ceux de ses fichiers d'instructions guident chaque changement : le `CLAUDE.md` de la racine, ceux des dossiers entre la racine et le module touché, et les rules de `.claude/rules/`. Un `CLAUDE.md` de sous-dossier, comme une rule avec `paths`, ne se charge qu'une fois qu'un fichier de son dossier est lu ou modifié : avant de concevoir un changement dans un module, lis ceux qui le concernent.
- **Proposer d'en ajouter une.** Quand la conception retient un pattern ou une convention qui vaudra pour d'autres changements et qu'aucun de ces fichiers n'écrit encore, propose dans le compte rendu, comme une décision à prendre, la ligne à ajouter et son endroit : le `CLAUDE.md` du module si elle ne vaut que pour lui, une rule de `.claude/rules/` si elle vaut pour plusieurs modules (avec `paths` sur leurs dossiers si elle ne vaut pas pour tous). La ligne dit un choix que le code ne montre pas seul, jamais une description du code. Ne l'écris qu'après mon accord.

### Sans projet : une question générale

Quand le skill sert sur une question générale, sans code de projet à lire :
- écrire `Sans projet : question générale` en tête ;
- prendre les options et les faits dans la question ;
- ne donner aucun poids qui n'est pas établi : sans source citée, aucun pattern n'est appelé convention ou habitude du projet, et un pattern connu mais pas vu est un conseil général ;
- marquer chaque affirmation sur un projet `NON VÉRIFIÉ` ou `DÉDUIT`.
