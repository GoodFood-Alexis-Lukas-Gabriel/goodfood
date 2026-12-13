# Installer les outils IA du projet

Les serveurs MCP partagés sont déclarés dans [.mcp.json](../.mcp.json) :
Context7, Atlassian (Jira) et Playwright. Pour GitHub et Jira, voir aussi le
[guide de connexion](connexion-git-jira.md).

## 1. Activer les serveurs dans Claude Code

Ouvrir `goodfood/` dans Claude Code. Au premier lancement, accepter la
confiance du dossier, puis les serveurs du projet quand Claude Code les
présente. Vérifier ensuite la liste avec `/mcp`. Aucun contournement des
permissions n'est configuré.
[Documentation MCP](https://code.claude.com/docs/en/mcp#project-scope).

Pour retirer un serveur : retirer son entrée de `.mcp.json`, puis relancer
Claude Code. Les paquets déjà téléchargés restent dans le cache npm du poste.

## 2. Context7 : documentation des bibliothèques

Le serveur `https://mcp.context7.com/mcp` marche sans clé. Exemple :

```text
Utilise Context7 pour vérifier la configuration JWT pour les versions déclarées
dans la gateway. Si elles ne sont pas définies, demande-les-moi.
```

Une clé personnelle donne des quotas plus hauts. Elle reste dans
l'environnement du poste, jamais dans Git ni dans le chat : voir
[la note de recherche](recherches/claude-code-shared-settings.md). Si un appel
échoue pour authentification ou quota, Claude doit le dire et ne pas prétendre
avoir lu la documentation. [Source Context7](https://github.com/upstash/context7).

## 3. Playwright : piloter un navigateur

Le serveur est lancé par `npx` avec `@playwright/mcp@0.0.80`, en mode
`--headless --isolated` : il ne réutilise pas les sessions du navigateur
personnel. Il demande Node.js 18 ou plus, avec `npm` et `npx` dans le PATH du
terminal qui lance Claude Code. Vérifier :

```bash
node --version
npx -y @playwright/mcp@0.0.80 --help
```

La seconde commande télécharge le paquet si nécessaire. S'il manque un
navigateur ou une dépendance du système, suivre l'indication du serveur.
[Source Playwright MCP](https://github.com/microsoft/playwright-mcp).

Premier essai, une fois le serveur visible dans `/mcp` :

```text
Utilise Playwright pour ouvrir about:blank et dis si le navigateur démarre.
```

Ensuite, donner l'URL réelle de l'appli React démarrée et le parcours à
vérifier. Le navigateur ne valide pas l'appli mobile native et ne remplace pas
les tests automatisés du dépôt. Un parcours avec commande ou paiement utilise
seulement les données de démo et les providers Sandbox ou Mock.
