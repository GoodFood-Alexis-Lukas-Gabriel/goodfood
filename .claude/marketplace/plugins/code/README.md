# code

Réfléchir au code avant et après l'avoir écrit : comprendre la demande, peser les options, voir les effets de bord, choisir les données, les patterns et les tests, relire le code écrit, et mener un ticket du tri jusqu'au compte rendu. Le plugin a neuf skills et trois agents.

## En clair : ce qu'il t'apporte

**État** : en service ; son efficacité est en cours de mesure.

Il fait travailler Claude comme un développeur rigoureux : comprendre la demande avant de coder, peser les options, voir ce que le changement risque de casser, écrire les tests, relire le code. Il peut aussi mener un ticket (une demande de travail écrite, par exemple dans Jira) de bout en bout.

**Pour qui, et quand.**
- **Développeurs** : à chaque ticket, bug ou refactoring.
- **Fonctionnels, analystes et chefs de projet** : le plugin les concerne aussi, du côté des demandes. Son skill `requirements` est fait pour les demandes floues, écrites en une ligne ou par quelqu'un qui n'est pas technique. Attends-toi à recevoir des questions précises, chacune avec une réponse par défaut, et un verdict sur le ticket : prêt, déjà fait (le code le fait déjà), sans fondement, incomplet ou bloqué.
- **Direction** : moins de reprises après livraison, des choix techniques expliqués par écrit.

**Ce qu'il apporte.**
- Une demande comprise avant d'être codée, avec ses conditions d'acceptation.
- Des options comparées sur les mêmes critères, la plus simple en premier.
- La liste de ce que le changement risque de casser, et des vérifications à faire.
- Une relecture indépendante, avant et après le code.
- Rien n'est codé avant que le développeur ait accepté le plan.

**Ce qu'on peut en attendre.**
- Il ne se lance pas toujours seul. Sur la demande « fais le ticket suivant », il ne s'est lancé dans aucun des 6 essais : mieux vaut le demander par son nom.
- Sa place définitive dans le catalogue sera décidée après des essais comparatifs en cours.
- Son skill `tests` est encore un prototype.

**Cas réel (9 et 10 novembre 2026).** En 16 séances pour créer 4 petits outils de bureau, le plugin ne s'est jamais lancé. Les mêmes fichiers ont été recopiés d'un outil à l'autre sans que personne propose de les mettre en commun, et il a fallu regrouper 28 copies à la main. Le skill a été réparé. Sur 20 essais suivants, aucun n'a recopié avant de proposer la mise en commun.

**Cas réel (1ᵉʳ décembre 2026).** Sur un ticket du catalogue, la relecture du plan a trouvé 7 manques avant qu'une ligne de code soit écrite, dont deux qui rendaient le plan impossible.

**Cas réel (7 et 8 décembre 2026).** La relecture finale d'un autre ticket a trouvé un vrai défaut avant livraison : un fichier dont le nom contenait un accent échappait à un contrôle. Il a été corrigé avant d'arriver chez quiconque.

**Exemple, fonctionnel.** Un fonctionnel écrit le ticket : « Les clients disent que l'export plante depuis la mise à jour. » Le développeur lance le plugin. Claude trie ce qui est su, ce qui est supposé et ce qui manque, puis renvoie deux questions : quel export, et depuis quelle version ? Chacune a une réponse par défaut. Le fonctionnel répond en deux lignes, et le développeur part sur la bonne cause au lieu de deviner.

## Pourquoi ce plugin existe

Dans le travail passé, certains gestes voulaient dire que la conception ou la correction partait dans la mauvaise direction. Le plugin les appelle des red flags et les fait vérifier à chaque skill. Ceux propres au code :

- **Un mécanisme plus lourd que le besoin** : une abstraction sans deuxième appelant, un cache ou un lock « au cas où ça grossit », 15 cas de test pour un petit changement.
- **Des options pas argumentées** : une seule option sans dire pourquoi, une habitude du projet rejetée sans raison, ou au contraire réutilisée alors qu'elle ne colle pas.
- **Une valeur réglée à la main sur l'exemple** : un seuil ajusté jusqu'à ce que le cas signalé passe.
- **Un document produit vérifié seulement par des assertions** : un PDF, un mail ou un export que personne n'a regardé.
- **Une valeur en dur** : un chemin, un nom de fichier ou un nombre qui a un sens, écrit tel quel dans le code.

Les skills demandent aussi de prouver ce qu'ils disent : chaque affirmation cite la ligne de code lue, ou porte une étiquette (`DÉDUIT`, `NON VÉRIFIÉ`, `INCONNU`).

## Comment s'en servir

Les skills se lancent tout seuls quand la demande leur correspond, ou à la main avec `/code:<skill>`, par exemple `/code:impact`. Ils lisent eux-mêmes le code du projet. Sans projet, ils répondent à une question générale et le disent en tête.

Les skills proposent ; la décision reste à toi. Chaque choix qu'ils ne tranchent pas va sous « À décider par toi », avec une valeur par défaut.

Le plugin n'a pas de hook : rien à régler après l'installation. Pour le couper dans un projet qui n'est pas du code, mettre dans `.claude/settings.local.json` du projet : `{"enabledPlugins": {"code@redlab-toolbox": false}}`, puis relancer Claude ou taper `/reload-plugins`.

## Comment il marche

### Les règles communes (`shared/common-rules.md`)

Les neuf skills et les trois agents lisent ce fichier au lieu de répéter les mêmes règles. Il contient les red flags du code (ci-dessus), la façon d'écrire un compte rendu (lisible sans la conversation, rien de répété, pas de section remplie pour la forme) et la façon de citer le code. Il pose aussi l'**option 0** : le plus petit changement qui réutilise ce que le projet fait déjà. Elle vient toujours en premier dans une comparaison.

### `requirements` : comprendre la demande

Se lance au début d'une demande floue, écrite en une ligne, ou d'un rapport de bug dont la cause est devinée. Exemple : « les clients disent que l'export plante depuis la mise à jour ».

Il trie ce qui est su, ce qui est supposé et ce qui manque, et ne pose que les questions dont la réponse changerait la conception. Il rend un verdict (`PRÊT`, `DÉJÀ FAIT`, `SANS FONDEMENT`, `INCOMPLET` ou `BLOQUÉ`), la taille de la demande, les faits avec leur source, les hypothèses, les questions bloquantes avec une réponse par défaut, et des conditions d'acceptation. Si le code fait déjà ce qui est demandé, il le montre au lieu d'inventer du travail.

### `tradeoffs` : peser les options

Se lance quand une demande admet plusieurs conceptions crédibles, ou quand la discussion glisse vers une structure plus lourde (événements, CQRS, microservices). Exemple : « on stocke l'historique dans une table à part ou dans la même ? ».

Il ne garde que les options qu'un développeur du projet pourrait vraiment choisir, l'option 0 en premier, et les juge toutes sur les mêmes critères : ce qu'elles couvrent, la cohérence avec le projet, leur portée, le retour arrière, le coût et les risques. Il part de la plus petite portée et ne monte que pour une raison nommée. Il rend un tableau de comparaison, une recommandation, ce qui la ferait changer, et ce qui est remis à plus tard. Sa grille des patterns de structure est dans `references/architecture-grid.md`.

### `impact` : voir les effets d'un changement

Se lance avant de coder un changement qui touche un élément partagé : un composant ou un endpoint utilisé à plusieurs endroits, une valeur par défaut, un code d'erreur, le schéma de la base, la session. Exemple : « je change le format de date rendu par cette API ».

Il cherche chaque lecteur de ce qui change et le confronte à ce qu'il attend. Il n'ouvre un contrôle (migration, compatibilité, sécurité, accès en même temps, performance, logs) que si le code ou la demande le justifie ; les autres tiennent sur une ligne « Pas déclenché ». Il rend les éléments touchés, les contrôles, les cas limites, le plus petit ensemble de vérifications, les défauts vus à côté, et ce qui n'a pas été vérifié.

### `data-model` : modéliser les données

Se lance quand une demande ajoute ou change des tables, des colonnes, des données calculées, des liens entre entités, des index ou une migration. Exemple : « il faut garder la devise de chaque facture ».

Il monte une échelle et s'arrête à la première marche qui suffit : aucun changement, réutiliser une entité, l'étendre, créer une entité, créer un stockage à part. Il rend la marche recommandée, le changement avec ses contraintes, les alternatives, ce qui arrive aux lignes existantes (migration, ordre de déploiement, retour arrière), les index et les cas de données à essayer. Ses principes sont dans `references/modeling-principles.md`.

### `data-structures` : choisir une structure en mémoire

Se lance quand le code doit regrouper, trier, garder les N premiers, dédoublonner ou chercher dans des données en mémoire, ou quand le choix d'une liste, d'une map ou d'un set est mis en question. Exemple : « affiche les 10 clients qui ont le plus commandé ».

Il liste les opérations, leur fréquence et le volume (avec sa source, ou `INCONNU`). Il préfère la structure la plus simple et laisse dans la requête ce que la base fait déjà bien. Pour un résultat faux, il corrige la logique, pas la structure. Ce qui doit être rangé en base est passé à `data-model`. Sa grille est dans `references/grid.md`.

### `patterns` : choisir un design pattern

Se lance quand un changement pose la question d'un pattern (Strategy, Factory, Decorator…), ou quand des `switch` sur un type, des blocs copiés ou des wrappers enchaînés semblent appeler une abstraction. Exemple : « ce `switch` sur le type de paiement grossit, on fait une Strategy ? ».

Il part de la façon dont le projet gère déjà ce cas. Un pattern n'est retenu que si son signe est dans le code et que deux variantes existent déjà ; sinon le verdict est `Pattern : aucun`, avec la construction simple. Il rend le verdict, la forme que prend le pattern dans le langage, le piège à éviter, les autres options et ce qui est laissé de côté. Son catalogue est dans `references/catalog.md`.

### `tests` : écrire les tests d'un changement

Se lance pour écrire, compléter, ranger ou relire les tests, ou quand un contrôle qui échoue donne envie de modifier un test. Exemple : « ajoute les tests de la remise fidélité ».

Il suit d'abord trois tests existants du projet. Un fichier de test par fonctionnalité, découpé seulement quand il grossit trop ; une idée par test, nommée d'après le comportement. Un comportement qui dépend de la base ou du framework ne se dit pas vérifié parce qu'un mock était d'accord. Affaiblir ou supprimer un test pour faire passer un contrôle est interdit : il s'arrête et demande. Il rend où vont les tests, les cas et ce qui ne se teste pas en unitaire.

### `standards` : garder le code au plus simple

Se lance quand un changement copie des fichiers d'un module dans un autre (« fais le même widget que celui de l'audio »), quand une conception grossit au-delà de la demande, ou pour relire le code écrit.

Il garde la plus petite conception qui livre toute la demande : réutiliser l'existant, puis le langage ou une dépendance déjà là, et seulement alors du code nouveau. Certains points ne sont jamais coupés : la validation des entrées, la sécurité, l'accessibilité, ce que la demande dit. Pour un fichier copié, il compte les versions : à la 2ᵉ, il copie et signale en une ligne qu'une mise en commun est possible ; dès la 3ᵉ, il propose la mise en commun avant de copier, sans l'imposer. Sur le code écrit, il contrôle les noms, les commentaires et le comportement caché. Il rend la conception, ce qui est laissé de côté, les contrôles à lancer et le comptage des copies.

### `orchestrate` : mener un ticket

Se lance quand tu commences un ticket, un bug ou un refactoring et qu'il faut le mener : « go sur PROJ-45 », un ticket collé, un incident en prod à corriger. Même avec la seule clé du ticket.

Il lit le ticket (avec une clé seule : le script Jira du projet `.claude/outils/jira-ro.sh` s'il existe, puis le connecteur Atlassian, sinon il te demande de coller le texte). Il le trie en 7 lignes (type, clarté, code voisin à copier, options, document produit, risques, urgence), puis choisit un chemin, de A (express, un fichier) à H (refactoring), plus X (question seule). Le chemin dit quels skills lancer, lesquels sauter et pourquoi, et si le travail part aux agents. Rien n'est codé avant que tu aies accepté une proposition, puis choisi de coder tout de suite ; sinon il s'arrête au plan enregistré dans `.claude/claude-reports/<clé du ticket>/plan.md`. Les chemins sont détaillés dans `references/paths.md`.

### Les agents : concevoir, implémenter, relire un ticket

Trois agents travaillent sur un ticket moyen ou grand, chacun à part, pour ne pas noyer la conversation principale. La note de conception est rangée dans `.claude/claude-reports/<clé du ticket>/plan.md` du projet.

- **`feature-designer`** lance les skills utiles au ticket et rend seulement la note de conception (besoin, preuves, options, recommandation, plan, effets, décisions laissées au développeur). Il ne modifie aucun fichier.
- **`feature-implementer`** code ce que la note acceptée décide, dans un seul dépôt, puis rend compte par rapport à la note. Il refuse de partir d'une note qui a encore des décisions ouvertes, s'arrête dès qu'il faudrait toucher quelque chose que le plan ne nomme pas, et ne commite jamais.
- **`change-reviewer`** relit, sans rien modifier, soit la note avant ta décision, soit le diff une fois le code écrit. Il lit lui-même le code et le diff au lieu de croire le résumé des autres agents.

## Limites

- Le skill `tests` est encore un prototype : son `SKILL.md` dit qu'il n'a pas été testé.
- Les agents suivent les « chemins » de ticket notés par une lettre, que choisit `orchestrate`. Pour les tickets qui touchent plusieurs modules, `feature-designer` utilise des skills de cet outil (`backend-patterns`, `frontend-patterns`) qui ne sont pas dans ce catalogue ; il ne les lance que s'ils sont présents.
