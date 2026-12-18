---
name: orchestrate
description: "Utiliser quand je commence, fais ou implémente un ticket, un bug ou un refactoring et que tu dois le mener : « je commence PROJ-123 », « go sur PROJ-45 », « fais le ticket PROJ-7 », « on s'y met ? » sur un ticket donné, un ticket collé, un bug remonté à corriger, un incident en prod à corriger, un refactoring à attaquer, un plan déjà enregistré à reprendre ou à coder, ou, pour un ticket donné, la question de combien d'analyse faire avant de coder et s'il faut passer par des agents. Même avec la seule clé du ticket, sans son texte. Pas pour : comprendre une demande vague sans la mener, ou vérifier la cause d'un bug sans le corriger (code:requirements), choisir un pattern (code:patterns), peser des options seules (code:tradeoffs), voir les effets d'un changement (code:impact), relire un diff déjà écrit, expliquer du code, ni une question sur Jira ou sur la méthode en général."
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/orchestrate/references/**)
metadata:
  version: 0.1.0
  sources: "Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Mener un ticket

## But
Choisir le chemin le plus léger qui couvre encore le vrai risque du ticket, lancer seulement les skills et les agents de ce chemin, et s'arrêter sur un plan défini. Ne coder que si le développeur le demande ; sinon le travail s'arrête au plan enregistré.

**Principe :** le chemin vient de signes qu'on observe dans le ticket et le code, jamais de l'impression qu'un ticket est « gros » ou « petit ». Chaque étape sautée est nommée, condensée, avec le signe qui justifie de la sauter.

**RÉFÉRENCE OBLIGATOIRE :** [references/paths.md](references/paths.md) (la chaîne, les sauts, les agents et l'arrêt de chaque chemin, avec des exemples ; ce que reçoit un agent).

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer).

**Dans tous les chemins, même pour une ligne, rien n'est codé avant que le développeur ait accepté une proposition (étape 4), puis choisi de coder tout de suite.** Seule exception : il demande en toutes lettres de sauter la proposition pour cette demande ; le dire alors, condensé, dans la réponse.

## Étape 0 : lire le ticket (seulement pour une clé sans son texte)
Le texte collé par le développeur passe avant tout : sauter cette étape. Pour une clé comme `PROJ-123`, essayer dans cet ordre et s'arrêter au premier qui rend le ticket :
1. **Script Jira du projet :** si `.claude/outils/jira-ro.sh` existe dans le projet ouvert, `.claude/outils/jira-ro.sh issue <KEY>`.
2. **Connecteur Atlassian**, s'il est autorisé dans la séance.
3. **Demander** au développeur de coller la description et les critères d'acceptation.

Règles :
- Dire quelles sources ont été essayées et ce que chacune a rendu. « Impossible de lire le ticket » ne se dit qu'après les trois.
- Ne jamais lire `.claude/outils/.jira.env`.
- En attendant la réponse, continuer avec le titre seul : le trier (souvent chemin D) et lire le code. Rien n'est écrit avant de connaître la description.

## Étape 1 : trier (7 lignes, avant tout skill)
Lire le ticket et faire une recherche au plus. Écrire :
- **Type :** fonctionnalité · bug · refactoring · question
- **Clarté :** critères d'acceptation donnés ? point d'entrée nommé ? cause devinée par celui qui signale ?
- **Analogue :** une mise en œuvre semblable vue dans le dépôt, oui / non. L'élément que le ticket dit insuffisant n'est jamais l'analogue (RF5)
- **Options :** les approches crédibles, au moins 2, ou pourquoi une seule, condensé (RF5)
- **Résultat visible :** le changement crée ou modifie un document produit (PDF, image, mail, export, rapport), oui / non (RF7)
- **Risques** (lister ceux qui tiennent) : données en base ou schéma · composant ou endpoint partagé par plusieurs appelants · contrat public ou code d'erreur · authentification ou droits · plusieurs modules liés par un contrat qui changent ensemble (back, fronts, modules IA)
- **Urgence :** incident en production, oui / non

## Étape 2 : chemin (la première ligne vraie gagne)
| # | Condition | Chemin |
|---|---|---|
| 1 | Le type est une question (« est-ce qu'on pourrait… », « est-ce possible… ») | **X** : note de conception seule, pas de code |
| 2 | Incident en production, cause connue | **E**, voie rapide |
| 3 | Le type est un bug | **E** : bug |
| 4 | Le type est un refactoring | **H** : refactoring |
| 5 | Pas de critères, ou pas de point d'entrée, ou auteur non technique | **D** : ticket flou ; trier à nouveau après les réponses |
| 6 | Le schéma ou des données en base changent | **F** : données (s'ajoute à C ; se combine avec G) |
| 7 | Plusieurs modules liés par un contrat (route, message, format de fichier) changent ensemble | **G** : plusieurs modules (s'ajoute à C) |
| 8 | Au moins 2 risques autres que ceux des lignes 6 et 7, ou au moins 2 options crédibles, ou la correction repose sur un algorithme, un seuil, une formule ou une règle de rendu | **C** : fonctionnalité standard |
| 9 | Analogue trouvé et au plus 1 risque | **B** : ticket clair |
| 10 | Un fichier, aucun risque | **A** : express |
| 11 | Aucune ligne ne tient (par exemple plusieurs fichiers, pas d'analogue, au plus 1 risque, une option) | Pas de chemin : le dire et demander lequel au développeur, **C** recommandé |

A et B sont réservés aux changements mécaniques : texte, faute, renommage, valeur de réglage, copie d'un analogue. Quand la justesse est un jugement (algorithme, seuil, formule, règle), RF5 et RF6 tiennent et le chemin est C au moins.

Dire le chemin en une phrase qui dit ce qu'il implique pour ce ticket, puis la lettre entre parenthèses, puis `parce que :` avec le numéro de la ligne gagnante (règles communes, partie 2).
- Mauvais : `Chemin B.`
- Bon : `Le changement copie un filtre de liste existant et touche un seul appelant (B, ticket clair), parce que : lignes 1 à 8 fausses, analogue à OrderController#list (l.42).`

Les skills sautés suivent, un par ligne : `Sauté : <skill> (<signe>)`.

## Étape 3 : qui fait le travail
Les agents du plugin s'appellent `code:feature-designer`, `code:feature-implementer` et `code:change-reviewer` (outil Agent) ; plus bas, leur nom court.

| Travail | Où |
|---|---|
| Chemins A, B | Dans la séance principale : un agent coûte plus qu'il ne rapporte |
| Conception de C, D, E, F, G, H | Agent `feature-designer`. Obligatoire pour F, G et pour une règle qui doit tenir à plusieurs endroits ; pour les autres, quand l'exploration couvre beaucoup de fichiers. Il ne renvoie que la note |
| Relecture de la note de C, F, G, H (avant l'arrêt) | Agent `change-reviewer` en mode note : il lit le fichier de plan seulement |
| Code de C, F, G, H, ou tout changement de plus de 3 fichiers | Agent `feature-implementer`, avec le chemin du plan accepté (`.claude/claude-reports/<KEY>/plan.md`), sa seule source, et le journal des décisions |
| Plusieurs modules (G) | Un implémenteur par dépôt, en parallèle, une fois le contrat accepté |
| Relecture du code de C, F, G, H | `change-reviewer`, avec le fichier de plan et le diff, jamais le résumé de l'implémenteur |

**Relecture de la note** (C, F, G, H) : la note est enregistrée, puis `change-reviewer` la lit. `READY` (rien ne manque) : passer à l'étape 4. `GAPS` (des manques) : trancher chaque affirmation non vérifiée qu'il nomme par un petit contrôle jetable (un agent qui ne laisse rien dans le dépôt), puis envoyer son rapport complet et les résultats en un message au **même** designer (`SendMessage`). Il corrige, ou conteste avec une preuve : un manque contesté va au développeur comme désaccord à trancher. Les affirmations du relecteur suivent les mêmes règles de preuve que celles du designer. Enregistrer la nouvelle version ; le même relecteur ne contrôle que ce qui a changé. Un seul tour : les manques restants vont en tête du rapport court, et le développeur décide d'un autre tour. Une affirmation porteuse `NON VÉRIFIÉ` qu'aucun contrôle n'a tranchée reste sous « Décisions laissées au développeur », comme une hypothèse qu'il accepte. Écrire dans le fichier de plan la ligne `Relecture : <libellé du relecteur>, READY | GAPS`, et la citer dans le rapport court.

## Étape 4 : arrêt pour décision (tous les chemins, A et B compris)
- **C, F, G, H, et D, E ou X quand le designer a écrit une note :** la note complète est dans le fichier de plan. Le terminal reçoit le rapport court : ce qui change, les décisions à prendre, ce que la relecture a changé, les manques restants, les risques, puis le chemin du fichier et la première question. Si la note a une section « Schéma », lancer `visual:choose` puis `visual:render`, qui écrit `.claude/claude-reports/<KEY>/diagram.html` et ne dessine que ce que liste cette section.
- **A, B, E traité dans la séance, voie rapide :** la proposition dans le terminal : les options (une seule demande la ligne qui dit pourquoi), la recommandée avec sa raison, chaque fichier créé ou modifié, chaque nouvelle classe avec son comportement et son nom, tout élément partagé touché avec ses autres utilisateurs, le contrôle prévu, et les red flags déclenchés avec leur justification.
- **Appui fragile :** une décision qui repose sur une affirmation `DÉDUIT`, `NON VÉRIFIÉ` ou `INCONNU` le dit là où elle est posée, condensé.
- **Comment demander :** une question à la fois, un sujet chacune, la recommandée en premier. `AskUserQuestion` (recommandée marquée `(Recommandé)`, aperçu du code quand les options diffèrent dans le code) seulement si la question et ses options se lisent seules : le texte écrit avant la boîte peut ne pas s'afficher. Sinon en texte, le contexte d'abord. Sans `AskUserQuestion`, demander en texte et s'arrêter. Noter chaque réponse dans le fichier de plan dès qu'elle arrive. Une décision qui demande plus de contexte que quelques lignes retourne au designer.
- **Ensuite :** la proposition acceptée est le plan. Coder tout de suite, ou s'arrêter, comme le dit [references/paths.md](references/paths.md) (« Fin de chaque chemin »).

## Étape 5 : arrêts (s'arrêter, ne jamais forcer)
S'arrêter quand apparaît : un besoin que le plan ne nomme pas (classe, fichier, comportement) · un appelant absent de la liste des effets · un fichier hors du plan · une deuxième option crédible · un red flag sans justification solide · un contrôle marqué « Pas déclenché » qui tient maintenant (migration, contrat) · une question de conception en cours de code.

L'implémenteur renvoie un rapport d'arrêt ; le développeur choisit : **rouvrir la conception** (un nouveau `feature-designer` avec le journal et l'état actuel, puis relecture de la note et nouvel arrêt) ou **sa propre solution**, ajoutée au fichier de plan. Ne jamais improviser la réponse dans le chat. Même règle quand la séance principale code (A, B) : une courte question (le besoin, ce qu'il toucherait, les options), puis le choix du développeur.

## Étape 6 : vérifier
Lancer les contrôles du chemin, et `code:standards` sur les lignes écrites. Les tests suivent `code:tests`. Si **Résultat visible** vaut oui, ajouter le test d'aperçu de RF7 et donner au développeur le chemin du document produit.

## Étape 7 : compte rendu
Après le code et la relecture, le compte rendu final va dans `.claude/claude-reports/<KEY>/compte-rendu.md` (règles communes, partie 2). Il dit en une ligne chacun : le passage de `code:standards` sur les lignes écrites, et, pour un plan repris plus tard, le contrôle qu'il collait encore au code. A et B sans plan enregistré : pas de fichier, le compte rendu est dans le terminal.

## Erreurs fréquentes
| Erreur | À faire |
|---|---|
| Choisir le chemin à l'impression (« petit ticket ») | Les 7 lignes du tri, puis la première ligne vraie du tableau |
| Donner la lettre seule (« chemin C ») | La phrase d'abord, la lettre entre parenthèses, `parce que :` |
| Coder après un « vas-y » sans proposition acceptée | Étape 4, même en A ; sauter seulement sur demande explicite |
| Donner au relecteur ou à l'implémenteur un résumé du plan | Le chemin du fichier de plan |
| Répondre soi-même à un arrêt de l'implémenteur | Le développeur choisit : rouvrir la conception ou sa solution |
| Dire « impossible de lire le ticket » après une seule source | Les trois sources de l'étape 0, dites dans la réponse |
