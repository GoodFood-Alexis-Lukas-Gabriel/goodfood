# Réglages partagés de Claude Code (`.claude/settings.json` et `.mcp.json`)

## Question

Le 13/12/2026, pour la décision 8 de la refonte de la config IA, trois questions :
- que peut faire un `.claude/settings.json` commité pour toute l'équipe, en particulier pour empêcher Claude de lire les fichiers de secrets ?
- quelle URL donner au serveur MCP Atlassian ?
- faut-il une clé pour Context7 ?

Le 13/12/2026 aussi : pourquoi la règle `allow` `Edit(/CLAUDE.local.md)`, mise dans `.claude/settings.local.json` puis dans `.claude/settings.json`, n'empêche pas Claude de demander avant de modifier `CLAUDE.local.md`.

## Réponse

**Ordre des règles entre fichiers**
- Les règles de tous les fichiers de réglages (utilisateur, projet, local) s'ajoutent les unes aux autres : aucun fichier ne remplace les règles d'un autre.
- Elles s'évaluent dans l'ordre `deny`, puis `ask`, puis `allow`, quel que soit le fichier d'où elles viennent. Une règle `ask` l'emporte donc sur une règle `allow`, même plus précise.
- Le mode `auto` ne lève pas une règle `ask`.
- Un hook PreToolUse qui renvoie `allow` ne la lève pas non plus.
- Aucun moyen documenté ne permet à un projet de lever une règle `ask` posée dans `~/.claude/settings.json`.
- Cas du 13/12 : `~/.claude/settings.json` contient `"ask": ["Edit(**/CLAUDE.local.md)"]`, ajouté par l'installeur du catalogue redlab-toolbox (`RECOMMENDED_ASK` dans `plugins/setup/scripts/install.py`). C'est elle qui fait demander.

**Chemins dans une règle**
- `/chemin` part de la racine de la session (le dossier ouvert), pas de la racine du disque : `Edit(/CLAUDE.local.md)` vise bien `CLAUDE.local.md` à la racine du projet.
- `//chemin` est un chemin absolu ; `**/` veut dire « à n'importe quelle profondeur ».

**Import dans `CLAUDE.local.md`**
- `CLAUDE.local.md` peut importer un autre fichier avec `@chemin` (pas entre guillemets ni dans un bloc de code). Le fichier importé est chargé avec lui.
- Le chemin est relatif au fichier qui importe : `@.claude/suivi-local.md` vise `<projet>/.claude/suivi-local.md`.
- Essayé le 13/12/2026 : une séance `claude -p` neuve recopie un point de `.claude/suivi-local.md`, importé par `CLAUDE.local.md`. En mode `auto`, modifier ce fichier n'affiche aucune demande, parce que la règle `ask` ne le vise pas.

## Réponse (réglages partagés)

**Règles `deny`**
- Une règle comme `Read(./.env)` dans le `.claude/settings.json` du projet s'applique dès l'ouverture du dossier, avant que le membre ait accepté de faire confiance au dossier.
- Elle bloque les outils Read, Edit, Write, Grep et Glob.
- Dans Bash, elle ne bloque qu'au mieux : les redirections et les commandes de fichier que Claude Code reconnaît (`cat`, `head`, `tail`, `sed`, `tee`). D'autres commandes peuvent encore lire le fichier, par exemple un `grep -r` sur le dossier ou un script.
- Le `.gitignore` ne remplace pas une règle `deny` (vérifié le 2026-12-13) : le réglage `respectGitignore` ne retire les fichiers ignorés que du sélecteur `@`, et pour bloquer la lecture d'un fichier la doc demande une règle `Read` en `deny`. Les noms des fichiers de secrets sont donc écrits à deux endroits : dette DL-01 de `docs/livret-scrum.md` (« Dettes et limites acceptées »).

**Fermer Bash aussi**
- La doc propose le sandbox de Bash : `sandbox.credentials` en mode `deny` cache le contenu d'un fichier aux commandes Bash.
- Son exemple est dans `~/.claude/settings.json`. Rien ne dit que ce réglage marche depuis le fichier d'un projet.

**Ce qui attend la confiance du dossier**
- `permissions.allow`, `extraKnownMarketplaces` et la plupart des `env` ne s'appliquent qu'après la confiance.
- `enabledMcpjsonServers`, écrit dans le fichier du dépôt, est ignoré tant que le dossier n'est pas approuvé.

**`.claude/settings.local.json`**
- Claude Code l'ajoute à l'exclusion Git globale la première fois qu'il l'écrit.
- S'il est créé à la main, il faut l'ajouter au `.gitignore`.

**Variables dans `.mcp.json`**
- `${VAR}` et `${VAR:-défaut}` sont remplacés par leur valeur dans `url` et `headers`.
- Une variable absente et sans défaut reste écrite telle quelle.

**Atlassian**
- Les deux pages officielles donnent `https://mcp.atlassian.com/v2/mcp`, l'adresse déjà dans `.mcp.json`.
- OAuth 2.1 est la méthode recommandée. Un jeton d'API est possible si l'administrateur l'active.
- À partir du 1er mars 2027, les usages de la v1 passeront aux outils de la v2.

**Context7**
- Le serveur marche sans clé. Une clé gratuite donne des limites plus hautes et l'accès aux dépôts privés.
- La clé passe dans l'en-tête `Authorization: Bearer <clé>`.
- Ce que fait le serveur avec une clé vide ou fausse n'est pas documenté.

## Sources

**Claude Code**
- https://code.claude.com/docs/en/permissions.md, sections « Read and Edit », « What a Bash rule doesn't match » et « Project allow rules and workspace trust » :
  - « can also apply to redirection targets and file commands it recognizes, such as `cat`, `head`, `tail`, `sed`, and `tee` » ;
  - « In Bash, some commands can still read or change a denied file » ;
  - « `deny` and `ask` rules aren't affected, since they only restrict ».
- https://code.claude.com/docs/en/settings.md, section « The key waits for trust » : « `deny` and `ask` rules apply right away. »
- https://code.claude.com/docs/en/sandbox-setup.md, section « Deny access to your credentials » : « To block Claude's Read tool too, add a Read deny rule ».
- Lues le 13/12/2026 (Context7) pour la dette des noms de fichiers de secrets :
  - settings-reference, « respectGitignore » : « Control whether the `@` file picker leaves out files that match `.gitignore` patterns » ;
  - permissions, « Read and Edit » : « To block Claude's file tools from reading a file or directory, add a `Read` deny rule for its path ».
- Doc Claude Code, pages mcp.md (« Project-scoped servers », « Environment variable expansion ») et settings.md (« Settings files and who they affect »), lues le 12/12/2026 pour le diagnostic de la config IA.
- Lues le 13/12/2026 pour la règle `allow` de `CLAUDE.local.md` :
  - permissions.md, « Manage permissions » : « Rules are evaluated in order: deny, then ask, then allow. » et « a matching ask rule prompts even when a more specific allow rule also matches the same call » ;
  - permissions.md, « Settings precedence » : « Claude Code combines the permission rules from every settings level » ;
  - settings.md, « Lists merge instead of overriding » : « Claude Code combines the lists instead of picking one » ;
  - permissions.md, « How path patterns match » : « The single leading slash anchors at the settings source, not the filesystem root. Use `//Users/alice/file` for absolute paths. » ; « Where a pattern anchors » : « Local settings rules anchor at the session's primary working directory » ;
  - permissions.md, « Bash > Compound commands » : une règle ask « still prompts you [...] even in auto mode » ;
  - permissions.md, « Precedence among rules, hooks, and mods » : « a matching ask rule still prompts even when the hook returned `"allow"` or `"ask"` » ;
  - memory.md, « Import additional files » : « Imported files are expanded and loaded into context alongside the CLAUDE.md that references them. » et « Relative paths resolve relative to the file containing the import ».

**Atlassian**
- https://developer.atlassian.com/cloud/rovo-mcp/guides/getting-started/ : « OAuth 2.1 is the recommended method ».
- https://support.atlassian.com/atlassian-rovo-mcp-server/docs/getting-started-with-the-atlassian-remote-mcp-server/ : `claude mcp add --transport http atlassian https://mcp.atlassian.com/v2/mcp`. Le 12/12, cette page donnait encore `/v1/mcp/authv2`.

**Context7**
- https://github.com/upstash/context7 :
  - « pass your API key via the `Authorization: Bearer YOUR_API_KEY` header » ;
  - « API Key Recommended: Get a free API key ... for higher rate limits ».
- https://context7.com/docs : « No API key is needed. »

## Limites

- Les citations ont été relevées par des sous-agents. Je ne les ai pas relues mot à mot.
- Essai du 13/12/2026, avec `claude -p` dans un dossier jetable jamais approuvé, et les règles `Read(/**/.env)`, `Read(/**/.env.*)`, `Read(/**/*.env)`, `Read(/**/*.pem)` et `Read(/**/*.key)` :
  - l'outil Read est bloqué sur `services/pay/.env`, `.env.local` et `services/pay/app.pem`, et lit un fichier ordinaire ;
  - `cat` sur ces fichiers est refusé en entier ;
  - `grep -r MARQUEUR services` affiche le contenu de `.env` et de `app.pem`, comme la doc le prévient.
- Pas essayé : Context7 avec un en-tête vide.
- Les limites de Context7 sans clé ne sont écrites nulle part.
- La page d'Atlassian sur le passage de la v1 à la v2 n'a pas été relue.
- Règle `ask` contre `allow` (13/12) : pas d'essai jetable ; la demande vue en séance concorde avec la doc. Le passage de hooks.md sur `permissionDecision` n'a été lu qu'en résumé ; la citation sur les hooks vient de permissions.md.

## Pourra resservir pour

- Les réglages partagés de Claude Code, et le paquet de plugins pour l'équipe (`enabledPlugins`, `extraKnownMarketplaces`).
- Les secrets Stripe et Mailjet (GF-47 et GF-62 dans `docs/cadrage-poc.md`).
- La politique de sécurité du SI notée par la grille.
