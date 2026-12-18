# Travailler avec Claude Code sur GoodFood

L'équipe travaille avec Claude Code. Il réalise la tâche demandée ; le membre
relit le diff, garde les décisions et doit savoir expliquer le code à l'oral.
Claude ne fait pas de pédagogie de lui-même : les demandes de la section 2
sont là pour qui en a besoin.

## 1. Où sont les instructions

Ouvrir `goodfood/`, la racine du dépôt, comme projet.

| Fichier | Contenu |
|---|---|
| `CLAUDE.md` | Contexte du projet et document à lire pour chaque besoin. |
| `.claude/rules/` | Règles chargées au démarrage, dont celles du POC à ne jamais casser. |
| `.claude/settings.json` | Interdit à Claude de lire les fichiers de secrets (`.env`, `.pem`, `.key`). Certaines commandes, comme `grep -r`, peuvent encore les lire. Déclare le catalogue de plugins du projet et active ses plugins. Interdit trois skills de `thinking` à qui a aussi le catalogue redlab-toolbox. |
| `.claude-plugin/marketplace.json`, `claude-plugins/` | Catalogue de plugins du projet (`goodfood`) : skills et agents copiés du catalogue redlab-toolbox. Voir [l'installation](installation-ia.md#4-plugins-du-projet). |
| `.mcp.json` | Serveurs MCP partagés : Context7, Atlassian (Jira) et Playwright. Voir [l'installation](installation-ia.md). |
| `CLAUDE.md` d'un module | Créé quand le module a du code : commandes de build et de test, conventions propres. Il se charge quand Claude lit un fichier du module. |

Chacun peut garder ses notes dans un `CLAUDE.local.md` à la racine et ses
réglages dans `.claude/settings.local.json` : les deux sont ignorés par Git.

Pour vérifier ce qui est chargé dans une séance : `/context all` (liste
**Memory files**) pour les instructions, `/mcp` pour les serveurs.
[Documentation Claude Code](https://code.claude.com/docs/en/memory).

## 2. Demandes utiles

### Comprendre ce que Claude a écrit

```text
Explique ce que tu viens d'écrire dans [module] : le trajet des données, ce qui
se passe en cas d'échec et ce que je dois savoir défendre à l'oral.
Ne modifie aucun fichier.
```

### Débloquer un problème

```text
Résultat attendu : [...]. Résultat observé : [...].
Commande et dossier d'exécution : [...]. Erreur complète, sans secret : [...].
Ce que j'ai déjà essayé : [...].
Distingue les faits des hypothèses et propose le contrôle le plus utile
avant tout correctif.
```

### Relire un diff

```text
Relis mon diff pour [objectif], sans modifier les fichiers.
Cherche d'abord les erreurs métier, les droits d'accès, les contrats et les
scénarios d'échec. Pour chaque problème : fichier, impact, scénario qui le
révèle et piste de correction. Dis aussi ce que tu n'as pas pu vérifier.
```

### Reprendre dans une nouvelle conversation

```text
Module et objectif : [...].
Décisions prises et sources : [...].
Fichiers modifiés : [...].
Commandes lancées et résultats : [...].
Point bloquant ou question en attente : [...].
Prochaine étape : [...].
Relis l'état du dépôt avant de continuer.
```

Ne pas recopier tout l'historique : garder les décisions, les preuves et les
questions ouvertes. Une courte note dans le ticket Jira ou la PR suffit.
