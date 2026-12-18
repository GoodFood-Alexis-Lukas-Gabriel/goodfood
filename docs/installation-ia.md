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

## 4. Plugins du projet

Le dépôt porte son propre catalogue de plugins, `goodfood` :
[.claude/marketplace/.claude-plugin/marketplace.json](../.claude/marketplace/.claude-plugin/marketplace.json),
et les plugins dans `.claude/marketplace/plugins/`. Ce sont des copies de plugins du catalogue
privé redlab-toolbox, pour que toute l'équipe les ait sans y avoir accès.
[.claude/settings.json](../.claude/settings.json) déclare ce catalogue et
active ses plugins.

Après la confiance du dossier, Claude Code propose d'installer les plugins ;
vérifier ensuite avec `/plugin`. Il les lit dans le dépôt GitHub, branche
`dev`, et non dans la copie de travail : une modification de `.claude/marketplace/`
n'est vue qu'après sa fusion dans `dev` et un `/plugin marketplace update
goodfood`.
[Documentation](https://code.claude.com/docs/en/plugins/install#add-a-private-marketplace).

Le dépôt est privé : Claude Code clone avec les accès Git du poste, sans rien
demander. Pour vérifier le sien :

```bash
git -c core.askPass= ls-remote https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood.git HEAD
```

Si la commande demande un mot de passe ou échoue : `gh auth login`, puis
`gh auth setup-git`. Une clé SSH sans phrase secrète marche aussi.

Limites :
- les copies ne suivent pas redlab-toolbox : une mise à jour se recopie à la
  main (dette DL-03 de [livret-scrum.md](livret-scrum.md)) ;
- les hooks de `session` et `learning` ne sont pas copiés : pas de rappel des
  notes de reprise ni des leçons notées au démarrage ;
- quelques renvois visent des skills non copiés (`thinking:diagnose`,
  `visual:*`, `ui:design`, `skills:stuck`, `project:intent`) : Claude ne les
  trouve pas.

Qui a aussi redlab-toolbox installé a deux plugins de même nom : pour un skill
de même nom, un seul s'affiche. Les copies étant identiques, c'est sans effet.
Les règles `deny` `Skill(thinking:...)` lui interdisent les skills de
`thinking` non retenus pour le projet.
