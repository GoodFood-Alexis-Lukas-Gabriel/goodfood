# Connexion Git, GitHub et Jira pour l'équipe

## Repères

- Dépôt : [GoodFood-Alexis-Lukas-Gabriel/goodfood](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood).
- Jira : [backlog GF, board 1](https://goodfoodalexisgabriellukas.atlassian.net/jira/software/projects/GF/boards/1/backlog).
- Conventions de branche, de commit et de PR, avec des exemples :
  [git-conventions.md](git-conventions.md). Protection de `dev` et
  de `main`, méthodes de fusion : [ci-cd.md](ci-cd.md).

## 1. GitHub : garder SSH, ajouter GitHub CLI

Git gère le dépôt et les branches ; GitHub CLI (`gh`) donne accès aux PR et à
GitHub Actions. Ce sont deux connexions à vérifier séparément. Installer `gh`
selon la [procédure officielle](https://github.com/cli/cli#installation), puis,
depuis `goodfood/` :

```bash
gh auth login --hostname github.com --git-protocol ssh --web --skip-ssh-key
gh auth status
gh repo view GoodFood-Alexis-Lukas-Gabriel/goodfood
```

La connexion se fait dans le navigateur, avec le compte personnel du membre.
`--skip-ssh-key` garde la configuration SSH existante. Si `gh` est connecté à
plusieurs comptes, `gh auth switch` choisit celui qui a accès au dépôt.
[Documentation gh auth login](https://cli.github.com/manual/gh_auth_login).

Vérifier le remote sans rien pousser :

```bash
git remote get-url origin
git ls-remote origin HEAD
```

Si SSH échoue, relever l'erreur et vérifier l'identité SSH autorisée pour ce
dépôt avant de créer ou remplacer une clé. Ne pas changer `origin` pour
masquer le problème.

Claude Code utilise le `gh` du terminal où il tourne. Si VS Code passe par SSH
distant, WSL ou un conteneur, installer et connecter `gh` dans cet
environnement-là.

## 2. Jira dans Claude Code

`.mcp.json` déclare déjà le serveur `atlassian`
(`https://mcp.atlassian.com/v2/mcp`, l'adresse recommandée par Atlassian) : ne
pas l'installer une seconde fois. Dans Claude Code, ouvrir `/mcp`, choisir
`atlassian`, accepter le serveur du projet si demandé, puis se connecter avec
son compte Atlassian personnel.
[Documentation Claude Code MCP](https://code.claude.com/docs/en/mcp) ·
[Documentation Atlassian](https://support.atlassian.com/atlassian-ai-gateway/docs/how-to-upgrade-from-atlassian-rovo-mcp-v1-to-atlassian-rovo-mcp-v2/).

Puis, dans une nouvelle conversation :

```text
Vérifie en lecture seule mon accès au site goodfoodalexisgabriellukas.atlassian.net
et au projet GF. Liste au plus cinq tickets avec leur clé, leur résumé et leur
statut. Ne crée et ne modifie rien.
```

La connexion reste propre au poste et au compte ; les fichiers partagés ne
contiennent que l'adresse du serveur. Le serveur n'est pas limité au projet GF
par son adresse : ce sont les droits Atlassian du compte qui décident de
l'accès. Si le site est refusé, relever le message et faire vérifier les droits
du compte, sans créer de token pour contourner.

## 3. Lier GitHub à Jira

Un administrateur connecte **GitHub for Atlassian** au site Jira et à
l'organisation `GoodFood-Alexis-Lukas-Gabriel`, en choisissant le dépôt
`goodfood`. Vérifier d'abord si l'intégration existe déjà. C'est indépendant
de la connexion de Claude Code. Une fois l'intégration active, la clé du ticket
dans la branche, le message de commit et le titre de PR relie ces éléments au
ticket.
[Documentation GitHub for Atlassian](https://support.atlassian.com/jira-cloud-administration/docs/github-integration-faq/).

Le préfixe est **GF** (décidé le 13/12/2026). Le projet Jira a été créé avec la
clé `SCRUM` : sa clé doit être `GF`, sinon les clés `GF-…` ne se relient à aucun ticket.
Ne pas renommer d'anciennes branches ni réécrire l'historique pour cette convention.
Pas de *smart commits* (commandes `#comment`, `#time` ou `#<transition>` dans un
message de commit) : leur réglage doit rester coupé dans Jira (Settings > Jira apps >
DVCS accounts). Les statuts suivent les automatisations Jira décrites dans
`pilotage-soutenance.md` §3, qui ne vont jamais jusqu'à `Terminé` : une PR fusionnée
n'établit pas à elle seule tous les critères de la Definition of Done.
