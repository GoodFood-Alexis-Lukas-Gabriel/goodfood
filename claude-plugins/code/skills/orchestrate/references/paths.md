# Les chemins

Chaque chemin dit : quand il convient, la chaîne (les skills dans l'ordre), ce qui est sauté et pourquoi, qui fait le travail, l'arrêt, et un exemple. Un skill non nommé n'est pas lancé. Le verdict de `feature-designer` (`PROCEED`, `ALREADY SATISFIED`, `UNFOUNDED`, `BLOCKED`) décide de ce qui est consulté : tout chemin qui passe par lui peut s'arrêter tôt.

## Fin de chaque chemin : un plan défini
Chaque chemin s'arrête à l'étape 4 (une proposition acceptée par `AskUserQuestion`), sauf si le développeur demande en toutes lettres de la sauter pour cette demande. La proposition acceptée est le **plan**, et le plan est le livrable : les étapes « coder » plus bas ne se font que si le développeur le choisit.
- **Le fichier de plan :** `.claude/claude-reports/<KEY>/plan.md` du projet où la séance est ouverte (sans clé : le titre en minuscules, mots reliés par des tirets). La séance principale l'écrit avec `Write` : le designer ne fait que lire. Son contenu est la note du designer recopiée mot pour mot, jamais résumée, plus les lignes `Chemin :` et `Sauté :` et le journal des décisions. Chaque nouvelle version de la note (après la relecture, après un arrêt) est réécrite de la même façon, pour que le diff montre ce qui a changé.
- **C, F, G, H, et D, E ou X quand 🤖D a écrit une note : toujours enregistré**, avant la relecture de la note, avec le statut `Proposed`. Les réponses du développeur y sont notées au fur et à mesure ; quand toutes les décisions sont prises, le statut devient `Accepted (<date>)`. Le relecteur et l'implémenteur lisent ce fichier, jamais un message qui le redit.
- **A, B, E traité dans la séance, voie rapide :** la proposition reste dans le terminal ; l'enregistrer est un choix du développeur, demandé avec la décision ci-dessous. Exception : quand 🤖I code, le plan est toujours enregistré (c'est sa seule source). Enregistrée, elle contient la proposition de l'étape 4 et les réponses, statut `Accepted (<date>)`.
- **Demander**, une fois le plan accepté, par `AskUserQuestion` : `S'arrêter ici` d'abord, puis `Coder maintenant` (A et B : `Enregistrer le plan et s'arrêter`, `Coder maintenant`, `Enregistrer le plan et coder maintenant`). Une demande qui disait déjà de coder sans s'arrêter vaut réponse (le dire, condensé).
- **S'arrêter :** donner le chemin du fichier de plan et s'arrêter.
- **Coder maintenant :** le chemin continue.
- **X** enregistre toujours sa note ainsi, statut inchangé (`Proposed`). Les sorties anticipées (verdicts `ALREADY SATISFIED`, `UNFOUNDED`, `BLOCKED` du designer, les questions de D) n'ont pas de plan et restent dans le chat.
- **Coder plus tard un plan enregistré :** vérifier d'abord que les fichiers et appelants qu'il nomme correspondent encore au code. Sinon, montrer les écarts au développeur, qui choisit : **adapter le plan** (seules les parties touchées sont reconçues, puis nouvel arrêt) ou **le garder tel quel** (le code absorbe les écarts).

Légende : ▶ dans la séance · 🤖D `feature-designer` · 🤖I `feature-implementer` · 🤖R `change-reviewer` (🤖R-note : en mode note, avant l'arrêt) · ⛔ arrêt pour le développeur.

---

## A. Express
**Convient :** un fichier, aucun risque, et le changement est mécanique (aucun jugement sur un algorithme, un seuil, une formule ou une règle) : libellé, texte, clé de traduction, style, valeur de réglage, faute évidente.
**Chaîne :** aucune. Lire vite le fichier et ses voisins, puis `code:standards` en garde-fou seulement si tu ajoutes quelque chose de neuf.
**Sauté :** `code:requirements` (rien à clarifier), la recherche dans le code (le fichier est nommé), `code:tradeoffs` (une option), `code:impact` (aucun risque).
**Qui :** ▶.
**Arrêt :** la proposition (option, raison, fichiers, contrôle) par `AskUserQuestion`.
**Vérifier :** le lint ou le contrôle de types du projet ; ouvrir l'écran si c'est du front.
**Exemples d'arrêt :** le « libellé » est partagé par une autre page ; la clé de réglage est lue par deux services → B ; la correction demande une valeur choisie à la main → C (RF6).
**Exemple :** renommer un bouton, corriger un accent, changer une pagination par défaut trouvée à un seul endroit.

## B. Ticket clair, un analogue existe
**Convient :** critères donnés, point d'entrée nommé, une mise en œuvre semblable dans le dépôt (pas l'élément que le ticket dit insuffisant), au plus 1 risque, et la justesse n'est pas un jugement sur un algorithme, un seuil, une formule ou une règle.
**Chaîne :** lire le code pour trouver l'analogue → `code:impact` (les lecteurs de l'élément changé) → coder → vérifier.
**Sauté :** `code:requirements` (le ticket est ses propres critères ; les redire, condensé), `code:patterns` (aucun choix ouvert : l'analogue est la seule option crédible), `code:tradeoffs` (l'option 0 est la seule crédible : le dire, condensé), la note de conception (la recherche et les effets en tiennent lieu).
**Qui :** ▶ ; 🤖I seulement si le changement touche plus de 3 fichiers.
**Arrêt :** la proposition qui cite l'analogue (`chemin:ligne`) par `AskUserQuestion`.
**Vérifier :** les contrôles de `code:impact` ; les tests de l'analogue comme modèle des nouveaux ; pour un document produit, le test d'aperçu de RF7.
**Exemples d'arrêt :** l'analogue n'est utilisé qu'une ou deux fois, sans rien qui l'impose (un précédent à peser, pas une convention : `code:tradeoffs`) ; un deuxième appelant apparaît → C.
**Exemple :** un nouveau filtre sur une liste quand trois autres listes filtrent déjà de la même façon ; une nouvelle colonne dans un tableau existant.

## C. Fonctionnalité standard
**Convient :** le ticket se comprend mais touche plusieurs appelants, ou admet plusieurs conceptions crédibles.
**Chaîne :** `code:requirements` → lire le code → `code:tradeoffs` (dès qu'un choix de conception est ouvert) avec `code:patterns`, `code:data-structures`, et `backend-patterns` / `frontend-patterns` s'ils sont présents dans la séance, selon le déclencheur → `code:impact` → note → relecture de la note → ⛔ → coder → relire.
**Sauté :** rien par défaut ; `code:tradeoffs` seulement quand aucun choix n'est ouvert (une option, avec la ligne qui dit pourquoi).
**Qui :** 🤖D écrit la note · 🤖R-note · ⛔ · 🤖I code · 🤖R relit.
**Arrêt :** le rapport court de l'étape 4, puis les décisions une à une, chacune avec une valeur par défaut. Accepter, changer ou refuser.
**Vérifier :** les vérifications de la note, reliées aux effets.
**Exemple :** un nouvel export à choisir entre flux et lot, utilisé par deux écrans.

## D. Ticket flou
**Convient :** une ligne, un ticket écrit par le métier, un retour client, pas de critères, pas de point d'entrée.
**Chaîne :** `code:requirements` → en parallèle, lire le code (il peut répondre à des questions que le ticket ne règle pas) → verdict. Quand 🤖D fait ce travail, son verdict se lit ainsi : `PROCEED` sans « Questions ouvertes » = `PRÊT` ; `PROCEED` avec des questions ouvertes = `INCOMPLET` ; `BLOCKED` = `BLOQUÉ` ; `ALREADY SATISFIED` = `DÉJÀ FAIT` ; `UNFOUNDED` = `SANS FONDEMENT` (même lecture en E).
- `PRÊT` → trier à nouveau : le ticket est maintenant B, C, F ou G ; continuer là.
- `INCOMPLET` → ⛔ envoyer les questions bloquantes à l'auteur, avec leurs valeurs par défaut ; la conception peut partir sur des hypothèses dites si le développeur l'accepte.
- `BLOQUÉ` → ⛔ s'arrêter ; la note, ce sont les questions.
- `DÉJÀ FAIT` / `SANS FONDEMENT` → sortir avec les preuves.
**Sauté :** tout ce qui suit le verdict tant que les questions n'ont pas de réponse.
**Qui :** 🤖D (ou ▶ pour un ticket court).
**Arrêt :** les réponses. Rien n'est codé sur une question bloquante sans réponse.
**Exemple :** « l'inscription ne marche pas bien pour certains utilisateurs », sans rôle, sans écran, sans erreur.

## E. Bug
**Convient :** un défaut signalé, avec ou sans cause devinée.
**Chaîne :** `code:requirements` (la cause est-elle une supposition de celui qui signale ? `SANS FONDEMENT` est un résultat valable) → lire le code (situer, reproduire en lisant, vérifier que le comportement « manquant » n'existe pas déjà) → verdict.
- cause confirmée → l'option 0 d'abord (le plus petit changement qui reprend ce que le projet fait déjà, règles communes, partie 3) ; `code:tradeoffs` seulement si deux corrections sont crédibles → `code:impact` (chaque appelant de l'élément corrigé) → ⛔ la proposition, toujours (avec une seule option, dire pourquoi) → **test de non-régression qui échoue d'abord** → correction → vérifier.
- `SANS FONDEMENT` / `DÉJÀ FAIT` → sortir avec les preuves et une réponse suggérée pour celui qui a signalé ; ne rien coder.
**Voie rapide (incident en production, cause connue) :** lecture limitée à la panne, effets limités aux lecteurs avec un retour arrière condensé (code / réglage / données), pas de note, une proposition condensée, la correction minimale, la note écrite après coup dans `.claude/claude-reports/<KEY>/plan.md`.
**Sauté :** `code:patterns` (une correction suit le pattern local), `code:data-model` (sauf si une valeur en base est le bug : alors F).
**Qui :** ▶ pour un bug situé ; 🤖D quand la cause est inconnue ; 🤖I pour une correction sur plusieurs fichiers.
**Vérifier :** le test de non-régression échoue avant et passe après ; les appelants de l'élément corrigé se comportent toujours ; pour un bug dans un document produit, le test d'aperçu de RF7.
**Exemple :** une liste top-N rend le mauvais ordre ; un contrôle de rôle marche sur la page mais pas sur la route.

## F. Fonctionnalité qui touche les données
**Convient :** nouvelle table, colonne, contrainte, donnée dérivée, nouveau chemin d'accès, ou migration sur un modèle existant. Se combine avec C et G.
**Chaîne :** la chaîne de C plus `code:data-model` (s'arrêter à la première marche qui tient) → `code:impact` avec le contrôle de migration ouvert (lignes existantes, ordre de déploiement, retour arrière des données) → note → relecture de la note → ⛔ → coder dans l'ordre expand → migrate → contract (d'abord ajouter le nouveau sans casser l'ancien, puis déplacer les données, puis retirer l'ancien) → relire.
**Sauté :** rien ; c'est le chemin où sauter coûte le plus.
**Qui :** 🤖D · 🤖R-note · ⛔ · 🤖I (le schéma d'abord, puis le code) · 🤖R.
**Arrêt :** les décisions sur le modèle et l'ordre de déploiement sont toujours demandées, même avec une valeur par défaut.
**Attention :** l'implémenteur écrit le script de migration et dit où il doit être appliqué ; il ne l'applique jamais.
**Exemple :** enregistrer un nouveau type d'événement (marche 2 : réutiliser l'entité existante) plutôt qu'une nouvelle table agrégée.

## G. Plusieurs modules
**Convient :** plusieurs modules liés par un contrat (route, message, format de fichier) changent ensemble : back, un ou plusieurs fronts, un module IA.
**Chaîne :** la chaîne de C, avec `backend-patterns` pour le back et `frontend-patterns` pour les fronts s'ils sont présents dans la séance (sinon le dire dans `Sauté`). La note fixe **le contrat d'abord** (route, contenu, codes d'erreur et de statut, format du message ou du fichier).
**Qui :** 🤖D · 🤖R-note · ⛔ (le contrat est accepté) · puis en parallèle un 🤖I par dépôt, chacun avec le même fichier de plan et seulement son dépôt · 🤖R sur chaque diff, puis un dernier contrôle que tous les côtés s'accordent sur le contrat.
**Sauté :** rien ; le travail en parallèle n'est permis que parce que les dépôts sont séparés.
**Vérifier :** chaque côté par rapport au contrat ; le chemin d'intégration (route, contenu, erreur) en lisant chaque côté, `NON VÉRIFIÉ` tant qu'il n'a pas tourné.
**Exemple :** un nouvel écran d'administration appuyé sur un nouvel endpoint ; une route du back dont un module IA lit le contenu.

## H. Refactoring
**Convient :** la structure change, le comportement non.
**Chaîne :** lire le code (l'unité et ses appelants) → `code:patterns` (un pattern se justifie-t-il, ou la réponse est-elle « aucun pattern » ?) → `code:standards` (garde-fou sur ce qui est proposé) → `code:impact` (lecteurs, équivalence de comportement) → note → relecture de la note → ⛔ → coder par petites étapes → relire.
**Sauté :** `code:requirements` (le but est dit par le développeur ; le verdict vient de la lecture du code), `code:data-model`, `code:tradeoffs` sauf si deux structures sont crédibles.
**Qui :** 🤖D écrit la note · 🤖R-note · ⛔ · ▶ pour coder une seule unité ; 🤖I pour plusieurs ; 🤖R toujours, la question de l'équivalence de comportement en premier.
**Vérifier :** les tests avant et après sont le même ensemble et passent ; si aucun ne couvre l'unité, écrire d'abord des tests qui figent le comportement actuel, comme une étape à part.
**Règle :** la forme simple, c'est le code existant déplacé sans changement ; le réécrire dans une autre forme est hors périmètre sauf si le but l'exige.
**Exemple :** sortir une méthode d'un long contrôleur ; remplacer trois wrappers copiés.

## X. Conception seule
**Convient :** une question, une estimation, un essai, « est-ce faisable ».
**Chaîne :** la note de conception de `feature-designer`, avec `code:tradeoffs` quand aucun précédent n'existe.
**Qui :** 🤖D ou ▶.
**Résultat :** la note, `Proposed`, enregistrée dans `.claude/claude-reports/<KEY>/plan.md` ; pas de code, aucun changement dans le code.

---

## Combinaisons d'un coup d'œil
| Situation | Chemin | Agents |
|---|---|---|
| Changement de texte ou de libellé | A | aucun |
| Nouveau filtre comme les trois existants | B | aucun |
| Nouvelle fonctionnalité, deux conceptions crédibles | C | D, I, R |
| « Ça ne marche pas pour certains utilisateurs » | D → nouveau tri | D |
| Bug signalé, cause devinée | E | D si la cause est inconnue |
| Incident en production | E voie rapide | aucun |
| Nouvelle table et nouvel écran | F + G | D, I (un par dépôt), R |
| Nettoyage d'une longue méthode | H | I seulement au-delà d'une unité, R |
| « Est-ce qu'on pourrait faire X ? » | X | D |

## Ce que reçoit un agent (le brief)
- le texte du ticket, mot pour mot ;
- la lettre du chemin et les lignes `Sauté :` avec leurs signes ;
- les racines des dépôts qu'il peut lire ou écrire ;
- le journal des décisions : chaque consigne du développeur (mot pour mot, date, où : chat principal ou directement à un agent) et chaque décision prise ;
- son libellé (`<rôle>-<n>`), qui ouvre son rapport ;
- pour 🤖I : le chemin du fichier de plan accepté, sa seule source (les décisions du développeur y sont), l'état actuel (fichiers changés, ce qui passe) et les notes d'environnement qui ont marché (commande de build, préparation des tests) ; pour 🤖R : le chemin du fichier de plan et la consigne de lire le diff lui-même, ou, en mode note, le fichier de plan seul.

## Hygiène des agents
- **Journal des décisions.** La séance principale tient une courte liste de chaque consigne du développeur (mot pour mot, date, où) et de chaque décision prise, et la recopie dans chaque brief. Quand un agent cite une consigne absente du journal, demander au développeur ; ne jamais répondre qu'elle « n'a pas été donnée ».
- **Un agent par phase** (conception, code, corrections après relecture, consolidation). Continuer un agent avec `SendMessage` seulement pour une petite suite dans la même phase ; une nouvelle phase part d'un nouvel agent avec un nouveau brief, pas l'historique.
- **Libellés.** Nommer chaque agent `<rôle>-<n>` (par exemple `implementer-2`) et préfixer par ce libellé tout ce qui est relayé au développeur, pour que les raisonnements de deux agents ne se mélangent pas.
