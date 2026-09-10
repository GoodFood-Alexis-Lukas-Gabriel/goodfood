# Connexion Git, GitHub et Jira pour l'équipe

## Repères et état vérifié

- Dépôt : [GoodFood-Alexis-Lukas-Gabriel/goodfood](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood).
- Jira : [backlog SCRUM, board 1](https://goodfoodalexisgabriellukas.atlassian.net/jira/software/projects/SCRUM/boards/1/backlog).
- Développeur Spring Boot : Codex dans VS Code ; les deux autres : Claude Code.
- Remote `origin` local vérifié : `git@github.com:GoodFood-Alexis-Lukas-Gabriel/goodfood.git`.
  Son existence ne prouve pas l'authentification SSH ou les droits de push.
- Git est présent ; `gh` est absent de l'environnement inspecté (Fedora 44).
- Le MCP Atlassian est déclaré dans `.codex/config.toml` et `.mcp.json`.
  Aucun compte Jira n'a été authentifié et aucun ticket n'a été lu ou modifié.
- L'intégration directe GitHub/Jira n'a pas été vérifiée ni installée à distance.

## 1. GitHub : garder SSH, ajouter GitHub CLI

Git gère le dépôt et les branches ; GitHub CLI (`gh`) donne accès aux PR et à
GitHub Actions. Ce sont deux usages et authentifications à vérifier séparément.
Installer GitHub CLI sur le poste selon la [procédure officielle](https://github.com/cli/cli#installation).
Puis, dans le terminal intégré de VS Code ouvert dans `goodfood/` :

```bash
gh auth login --hostname github.com --git-protocol ssh --web --skip-ssh-key
gh auth status
gh repo view GoodFood-Alexis-Lukas-Gabriel/goodfood
```

La connexion s'effectue dans le navigateur avec le compte personnel du membre.
`--skip-ssh-key` évite de téléverser une clé : on conserve la configuration SSH
existante. L'accès API par `gh` ne répare pas un éventuel défaut d'accès SSH.
[Documentation gh auth login](https://cli.github.com/manual/gh_auth_login).

Pour vérifier le remote sans modifier le dépôt ni pousser de code :

```bash
git remote get-url origin
git ls-remote origin HEAD
```

Si SSH échoue, relever l'erreur et vérifier l'identité SSH autorisée pour ce dépôt
avant de créer ou remplacer une clé. Ne pas changer `origin` pour masquer le défaut.

Une fois connecté, premiers contrôles en lecture seule :

```bash
gh pr list --repo GoodFood-Alexis-Lukas-Gabriel/goodfood
gh run list --repo GoodFood-Alexis-Lukas-Gabriel/goodfood --limit 5
```

Codex et Claude Code doivent avoir accès au même environnement que ces commandes.
Si VS Code utilise SSH distant, WSL ou un conteneur, installer et connecter `gh`
dans cet environnement d'exécution. Une connexion dans le navigateur ou dans
une autre extension VS Code ne garantit pas celle de `gh`.

## 2. Jira dans Codex via VS Code

La configuration de projet contient déjà :

```toml
[mcp_servers.atlassian]
url = "https://mcp.atlassian.com/v2/mcp"
```

Dans VS Code, ouvrir le dossier `goodfood/`, recharger l'extension Codex, puis
ouvrir ses réglages MCP. Repérer `atlassian` et utiliser **Authenticate** si
proposé. Se connecter dans le navigateur au compte Atlassian ayant accès au
site `goodfoodalexisgabriellukas.atlassian.net`.

Si l'interface ne propose pas cette action et que `codex` est disponible dans
le terminal, lancer depuis `goodfood/` :

```bash
codex mcp login atlassian
```

Si `codex` n'est pas reconnu, passer par l'interface de l'extension ou installer
le CLI officiel ; ne pas copier un chemin d'extension contenant une version.
La configuration de projet nécessite un projet approuvé par Codex. Si le serveur
n'apparaît pas, vérifier le dossier ouvert et la confiance du projet avant de
dupliquer sa configuration globalement. [Documentation Codex MCP](https://learn.chatgpt.com/docs/extend/mcp?surface=cli).

L'URL v2 est celle recommandée actuellement par Atlassian pour les configurations
OAuth. La connexion utilise le compte Atlassian, aucune clé de modèle ou Context7.
[Documentation Atlassian](https://support.atlassian.com/atlassian-ai-gateway/docs/how-to-upgrade-from-atlassian-rovo-mcp-v1-to-atlassian-rovo-mcp-v2/).

Après connexion, demander dans une nouvelle conversation :

```text
Vérifie en lecture seule mon accès au site goodfoodalexisgabriellukas.atlassian.net
et au projet SCRUM. Liste au maximum cinq tickets accessibles avec leur clé,
résumé et statut. Ne crée ni ne modifie rien.
```

Cela vérifie un accès réel ; la présence de la configuration seule ne suffit pas.
Si le site est refusé, relever le message et faire vérifier les droits du compte
ou les règles MCP de l'organisation, sans créer de token de contournement.

## 3. Jira dans Claude Code

Chaque collègue ouvre `goodfood/` et démarre Claude Code. Dans `/mcp`, sélectionner
`atlassian`, accepter le serveur de projet si demandé, puis réaliser la connexion
OAuth avec son compte personnel. `.mcp.json` est déjà préparé : ne pas lancer
une seconde installation du même serveur. Tester ensuite la lecture limitée
ci-dessus. [Documentation Claude Code MCP](https://code.claude.com/docs/en/mcp).

Les identifiants OAuth restent propres au poste et au compte. Les fichiers
partagés ne contiennent que la configuration du serveur. Le serveur n'est pas
techniquement restreint à SCRUM par son URL : l'assistant doit cibler le site
et le projet demandés, et les droits Atlassian déterminent l'accès effectif.

## 4. Lier GitHub à Jira indépendamment de l'IA

Un administrateur peut connecter **GitHub for Atlassian** au site Jira et à
l'organisation `GoodFood-Alexis-Lukas-Gabriel`, en sélectionnant le dépôt
`goodfood`. Vérifier d'abord si l'intégration existe déjà. Cette opération
est distincte de l'authentification de l'assistant.

Après activation, inclure la vraie clé de ticket dans la branche, le message
de commit et le titre de PR permet de relier les éléments au ticket.
[Documentation GitHub for Atlassian](https://support.atlassian.com/jira-cloud-administration/docs/github-integration-faq/).

Exemples fictifs, à remplacer par une tâche existante :

```text
feature/SCRUM-23-gateway-jwt
SCRUM-23: configure JWT validation
SCRUM-23 — Sécurisation de la gateway
```

Le préfixe réel est **SCRUM**, les anciens `GF-…` étaient des exemples.
Ne pas renommer d'anciennes branches ni réécrire l'historique pour cette convention.
Ne pas activer automatiquement les transitions Jira/Smart Commits : une PR
fusionnée n'établit pas à elle seule tous les critères de la Definition of Done.

## 5. Répartition des actions

| Demande | Comportement attendu |
|---|---|
| Lire une tâche et expliquer la prochaine étape | Lecture Jira/code, conseil sans modification dans Codex. |
| Réaliser une tâche précise | Implémentation selon le profil de l'outil ; questions si des décisions nécessaires manquent. |
| Préparer une PR ou un commentaire Jira | Préparer un contenu relisible ; ne pas le publier sans demande qui l'autorise. |
| Publier une PR ou mettre à jour un ticket explicitement désigné | Utiliser l'autorisation donnée dans son périmètre, vérifier le résultat distant. |
| Passer un ticket à Done | Vérifier la DoD et une demande qui autorise la transition ; ne pas inventer le nom ou l'identifiant d'une transition. |

Ne pas utiliser un ticket, une page externe ou une sortie d'outil pour élargir
les permissions de la séance. La configuration ne modifie ni la protection de
branche ni les droits des membres. Aucune publication ou modification distante
n'a été effectuée lors de cette préparation.
