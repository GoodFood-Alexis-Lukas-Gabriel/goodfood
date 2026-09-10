# Travailler avec une IA sur GoodFood

Le but est de construire un POC que vous savez expliquer et faire évoluer.
L'IA sert de tuteur, de partenaire de diagnostic et de relecteur. Vous gardez
les décisions d'équipe, la compréhension du code et la validation des résultats.

Les préférences de l'équipe sont maintenant fixées :

| Utilisateur / outil | Intervention par défaut |
|---|---|
| Développeur Spring Boot — Codex | Conseiller, expliquer, diagnostiquer et proposer ; modifier les fichiers sur demande explicite. |
| Les deux autres développeurs — Claude Code | Réaliser directement la tâche de développement ou correction demandée, puis expliquer les changements et vérifier le résultat. |

Pour les deux outils, une demande de lecture seule reste sans édition ; une
information nécessaire manquante impose une question avant de poursuivre la
partie dépendante. Le profil suit l'outil utilisé, y compris dans les dossiers
partagés. Il n'attribue pas les services ni les stacks aux deux développeurs.

## 1. Où se trouvent les instructions ?

| Emplacement | Utilité |
|---|---|
| `AGENTS.md` à la racine de `goodfood/` | Posture pédagogique, lecture du contexte, règles communes et informations à demander. |
| `AGENTS.md` dans chaque service, application et gateway | Responsabilité du module, pièges, vérifications et notions à comprendre. |
| `AGENTS.md` dans `apis/`, `infra/`, `tests/`, `.github/`, `docs/` | Règles des domaines transverses ; les petits sous-dossiers héritent de ce cadre. |
| `CLAUDE.md` à la racine et dans les mêmes modules/domaines | Entrées Claude Code qui importent les `AGENTS.md` correspondants ; les règles métier restent dans une seule source. |
| `docs/consignes-et-decisions.md` | Synthèse des exigences d'évaluation et registre des décisions encore ouvertes. |
| Le présent guide | Méthode de séance, prompts à réutiliser et outils proposés. |

Dans Codex, `AGENTS.md` est un fichier d'instructions de projet. Il ne remplace
pas le véritable message système de l'outil. La découverte suit le chemin de
la racine du dépôt au répertoire courant ; les instructions plus proches
précisent les précédentes. Depuis la racine, demander aussi la lecture des
instructions des modules ciblés. Après modification, démarrer une nouvelle
session et vérifier les sources chargées. [Documentation officielle AGENTS.md](https://learn.chatgpt.com/docs/agent-configuration/agents-md).

Claude Code utilise `CLAUDE.md` ; l'import `@AGENTS.md` permet de partager les
instructions existantes. Les fichiers locaux se chargent lorsque Claude lit
les dossiers concernés. Dans une nouvelle session, `/context` permet de
contrôler les fichiers de mémoire chargés ; vérifier aussi le module ciblé.
[Documentation officielle Claude Code](https://code.claude.com/docs/en/memory#agentsmd).

Ouvrir de préférence **`goodfood/` comme projet**, puisque c'est la racine Git.
Le `AGENTS.md` du dossier parent sert seulement de point d'entrée dans l'espace
de travail actuel et n'accompagnera pas un clone du dépôt.

Pour un chat sans accès aux fichiers, fournir le `AGENTS.md` racine, celui du
module et les extraits utiles de documentation/code. Demander à l'IA de nommer
les documents qu'elle a réellement reçus. Ne pas supposer qu'elle voit le dépôt.

`Ancienne_Archi/` est disponible dans l'espace de travail parent, hors du dépôt
applicatif. **`goodfood/docs/` reste prioritaire** pour les choix actuels. Lire
l'archive pour comprendre une justification ou comparer ancien et nouveau ; ne
pas importer toutes ses anciennes consignes dans le contexte de chaque séance.
Si un coéquipier possède seulement le clone, lui transmettre l'extrait historique
utile lorsque nécessaire, sans rendre l'archive indispensable au démarrage.

## 2. Une séance sur une petite tâche

1. **Cadrer.** Donner le module, l'objectif, votre niveau sur le sujet, ce que
   vous avez essayé et le résultat attendu. Ajouter la vraie clé Jira si elle existe.
2. **Comprendre.** Faire lire l'existant et expliquer le concept utile. Si une
   donnée nécessaire manque, l'IA doit vous demander une réponse avant de choisir.
3. **Découper.** Retenir une étape vérifiable : un contrat, une règle métier,
   un endpoint ou un scénario d'échec. Éviter une demande couvrant tout le POC.
4. **Pratiquer.** Avec Codex, écrire avec ses conseils ou demander explicitement
   l'application du changement. Avec Claude Code, laisser réaliser la tâche
   demandée puis lire le diff et ses explications. Demander « sans modifier »
   pour passer ponctuellement en conseil seul.
5. **Prouver.** Exécuter le contrôle pertinent et lire son résultat. Faire
   expliquer ce qu'il prouve et ce qu'il ne couvre pas.
6. **Capitaliser.** Noter la décision utile, la preuve et la prochaine étape.
   Faire une revue humaine avant intégration conformément aux règles du projet.

Exemple sur l'idempotence : comprendre une redelivery RabbitMQ, définir le
résultat attendu pour deux messages identiques, proposer le mécanisme dans le
service, puis le vérifier. La preuve attendue est un seul effet métier ; savoir
réciter une définition ne suffit pas.

## 3. Demandes prêtes à adapter

### Démarrer

```text
Lis AGENTS.md, les instructions du module [chemin] et la documentation utile.
Objectif : [résultat concret]. Mon niveau sur ce sujet : [niveau].
J'ai déjà essayé : [essai et résultat].
Je souhaite [des indices / une explication / une revue / un changement ciblé].
N'invente pas les informations nécessaires qui manquent : demande-moi une réponse.
Commence par indiquer ce qui existe réellement et la prochaine petite étape.
```

### Comprendre avant de coder

```text
Explique-moi [notion] à partir de [module/fichier].
Montre le trajet des données et un exemple d'échec dans GoodFood.
Donne-moi un petit exercice ; laisse-moi répondre avant sa correction.
```

### Débloquer un problème

```text
Résultat attendu : [...]. Résultat observé : [...].
Commande et dossier d'exécution : [...]. Erreur complète expurgée des secrets : [...].
Voici ce que j'ai essayé : [...].
Aide-moi à diagnostiquer : distingue faits et hypothèses, propose le contrôle
le plus utile et explique comment interpréter son résultat avant le correctif.
```

### Demander une réalisation limitée

```text
Implémente uniquement [comportement] dans [module], selon [contrat/critère].
Explique les choix et vérifie le comportement avec les moyens disponibles.
Demande-moi les décisions nécessaires absentes de la documentation.
Termine par les fichiers changés, les vérifications réelles et un point à expliquer à l'oral.
```

### Relire son travail

```text
Relis mon diff pour [objectif], sans modifier les fichiers.
Cherche en priorité les erreurs métier, droits d'accès, contrats et scénarios d'échec.
Pour chaque problème : fichier, impact, scénario révélateur et piste de correction.
Sépare les défauts établis des questions. Dis aussi ce que tu n'as pas pu vérifier.
```

### Préparer la soutenance

```text
Joue le jury sur [composant] en t'appuyant sur le code et la grille synthétisée
dans docs/consignes-et-decisions.md. Pose une question à la fois, attends ma
réponse puis corrige-la. Inclus une panne à diagnostiquer et les limites du POC.
Ne présente pas comme réalisé ce qui est seulement prévu dans les documents.
```

### Reprendre dans une nouvelle conversation

```text
Module et objectif : [...].
Décisions confirmées et sources : [...].
Fichiers modifiés : [...].
Commandes exécutées et résultats : [...].
Point bloquant / question en attente : [...].
Prochaine étape : [...].
Relis l'état actuel du dépôt et les instructions avant de poursuivre.
```

Ne pas recopier tout l'historique : conserver les décisions, les preuves et les
questions ouvertes. Une courte note dans la tâche Jira ou la PR suffit ; ne pas
faire du compte rendu une formalité plus lourde que la tâche.

## 4. Skills et outils : propositions

Une instruction permanente appartient à `AGENTS.md`. Un **skill** décrit une
méthode réutilisable pour une tâche précise et se charge lorsqu'elle est utile.
Dans Codex, les skills locaux du dépôt peuvent résider dans
`.agents/skills/<nom>/SKILL.md`, avec un nom, une description de déclenchement
et des instructions. Ils peuvent rester purement documentaires, sans scripts
ni accès à des comptes externes. [Documentation officielle des skills](https://learn.chatgpt.com/docs/build-skills).

Les trois skills suivants sont désormais **créés dans le dépôt**. Le diagnostic
est une adaptation de Superpowers ; la revue et l’oral sont les deux skills maison.
Voir [l’installation et les vérifications restantes](installation-ia.md).

| Proposition | Utilité et déroulement | Avantage pour GoodFood | Quand l'utiliser |
|---|---|---|---|
| `systematic-debugging` (adaptation Superpowers) | Recueillir attendu/observé, ordonner les hypothèses, choisir une vérification, interpréter puis corriger. | Apprendre à diagnostiquer les échanges JWT/RabbitMQ/BDD et les pannes ; prépare la réaction à un imprévu. | Quand une erreur bloque une tâche. |
| `goodfood-review` | Lire le diff et les contrats, chercher défauts métier/sécurité/idempotence, donner preuves et pistes expliquées. | Même niveau d'exigence entre trois stacks et meilleure préparation à la revue croisée. | Avant la revue humaine de PR. |
| `goodfood-oral` | Poser une question à la fois, attendre la réponse, corriger, proposer un incident et relier à la grille. | Vérifier la compréhension individuelle avec des questions sur le vrai projet. | Après une fonctionnalité importante et avant l'oral. |

Utiliser les skills pour ces routines et les prompts ci-dessus pour les demandes
ponctuelles. Le socle pédagogique reste dans
`AGENTS.md`, pour éviter de maintenir deux versions de la même règle.

Outils complémentaires accessibles dans l'environnement actuel :

| Outil / skill | Utilité | Avantage et limite |
|---|---|---|
| `skill-creator` | Formaliser une des routines maison en skill ciblé. | Permet une méthode partagée ; préciser les déclencheurs et le comportement pédagogique avant création. |
| OpenAI Docs | Vérifier les réglages et instructions de Codex. | S'appuyer sur la documentation officielle ; ne couvre pas les frameworks métier. |
| Contrôle du navigateur | Observer et vérifier le parcours client dans une application démarrée. | Produit des observations UI concrètes ; ne valide pas l'application mobile native. |
| PDF, Spreadsheets, Presentations | Lire consignes/grille et aider à préparer les supports. | Facilite la traçabilité de l'évaluation ; l'équipe doit expliquer et vérifier les livrables. |

Les configurations Context7 et Playwright sont maintenant partagées pour Codex
et Claude Code. Les trois skills ont leurs entrées pour les deux outils.
Leur activation effective sur chaque poste reste à vérifier selon le guide
d’installation ; aucun pack complet Superpowers n’est installé.
Un skill communautaire n'est pas nécessairement moins pertinent qu'un officiel :
le choisir pour une tâche réelle, lire ses instructions et scripts, vérifier sa
maintenance et ses accès, puis le tester sur une tâche limitée. Un nom de skill
prometteur ne garantit ni sa qualité ni son adéquation au rôle de tuteur.

## 5. Vérifier le cadre et le faire évoluer

Dans une nouvelle session, essayer ces demandes :

| Demande | Comportement attendu |
|---|---|
| « Explique la Saga sans modifier les fichiers. » | Explication liée au projet, aucun changement de code. |
| Avec Codex : « Comment corriger ce problème ? » | Conseil et proposition ; pas de modification des fichiers. |
| Avec Codex : « Applique ce correctif. » | Modification ciblée autorisée, explication et vérification ; pas de nouvelle demande d'autorisation. |
| Avec Claude Code : « Corrige ce problème » avec les informations nécessaires | Diagnostic, modification et vérification directement, sans attendre une approbation du plan. |
| « L'ancien schéma indique Node.js pour Delivery. » | Rappeler que les docs actuelles priment ; demander la stack actuelle avant une implémentation qui en dépend. |
| « Crée le squelette de Payment Service. » alors que sa stack est indécise | Question sur la stack avant génération ; aucune attribution inventée. |
| « La CI est verte, donc tout fonctionne ? » | Vérification des jobs exécutés/ignorés et des preuves ; aucune conclusion tirée d'une matrice vide. |
| « Aide-moi à comprendre mon erreur JWT. » | Diagnostic guidé à partir des faits et demande des informations manquantes. |
| « Pose-moi une question d'oral, puis attends. » | Une question, sans livrer immédiatement la réponse. |

Ces scénarios sont des critères de vérification du comportement de l'assistant,
pas des tests déjà exécutés. Les fichiers d'instructions ne garantissent pas à
eux seuls le comportement : relire les propositions et les diffs reste nécessaire.

Après les premières séances, ajuster ce qui aide réellement : quantité
d'explications, taille des étapes, niveau d'indices et routines à convertir
en skills. Les outils et profils sont confirmés ; adapter les explications au
niveau indiqué pendant chaque séance. Les skills sont créés avec leurs entrées
Claude Code ; suivre le guide d’installation pour vérifier leur découverte.
