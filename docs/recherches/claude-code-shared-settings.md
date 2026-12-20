# Réglages partagés de Claude Code (`.claude/settings.json` et `.mcp.json`)

## Question

Le 13/12/2026, pour la décision 8 de la refonte de la config IA, trois questions :
- que peut faire un `.claude/settings.json` commité pour toute l'équipe, en particulier pour empêcher Claude de lire les fichiers de secrets ?
- quelle URL donner au serveur MCP Atlassian ?
- faut-il une clé pour Context7 ?

Le 13/12/2026 aussi : pourquoi la règle `allow` `Edit(/CLAUDE.local.md)`, mise dans `.claude/settings.local.json` puis dans `.claude/settings.json`, n'empêche pas Claude de demander avant de modifier `CLAUDE.local.md`.

Le 19/12/2026, pour garder les conventions de chaque module dans son `CLAUDE.md` (GF-86) : quand Claude Code charge un `CLAUDE.md` de sous-dossier et une rule, et ce que reçoit un sous-agent.

## Réponse

**Ordre des règles entre fichiers**
- Les règles de tous les fichiers de réglages (utilisateur, projet, local) s'ajoutent les unes aux autres : aucun fichier ne remplace les règles d'un autre.
- Elles s'évaluent dans l'ordre `deny`, puis `ask`, puis `allow`, quel que soit le fichier d'où elles viennent. Une règle `ask` l'emporte donc sur une règle `allow`, même plus précise.
- Le mode `auto` ne lève pas une règle `ask`.
- Un hook PreToolUse qui renvoie `allow` ne la lève pas non plus.
- Aucun moyen documenté ne permet à un projet de lever une règle `ask` posée dans `~/.claude/settings.json`.
- Cas du 13/12 : `~/.claude/settings.json` contient `"ask": ["Edit(**/CLAUDE.local.md)"]`, ajouté par un installeur de plugins du poste de Gabriel. C'est elle qui fait demander.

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

## Réponse (plugins partagés, 18/12/2026)

Question : activer pour l'équipe les plugins `session`, `code` et `thinking`, avec seulement 3 skills de `thinking`.

- `extraKnownMarketplaces` et `enabledPlugins` dans `.claude/settings.json` déclarent le catalogue et les plugins. Le catalogue n'est pris en compte qu'après la confiance du dossier.
- `skillOverrides` ne s'applique pas aux skills d'un plugin. Le seul moyen côté projet est une règle `deny` `Skill(plugin:skill)`.
- Essai du 18/12, avec `claude -p` (Haiku) dans le dépôt : le skill interdit apparaît encore dans la liste que Claude voit, mais son appel est refusé (« Skill execution blocked by permission rules »).
- Sur le Mac de Gabriel, déclarer le catalogue avec une source GitHub dans le projet ne change pas sa source locale : `claude plugin marketplace list` affiche toujours `Folder` après la modification.

Sources (Context7, 18/12/2026) :
- settings-reference, « skillOverrides » : « Overrides don't apply to plugin skills, which you manage through `/plugin`. » ;
- skills, « Allow or deny specific skills with permission rules » : « `Skill(name)` matches exactly » ;
- settings-reference, « extraKnownMarketplaces » : « Claude Code honors entries in a repository's `.claude/settings.json` [...] only after you accept the workspace trust dialog ».

**Catalogue de plugins rangé dans le dépôt (essai du 18/12/2026)**
- Deux plugins de même nom (`code`) venant de deux catalogues s'installent et se chargent ensemble, sous le même préfixe `code:`. Quand ils ont un skill de même nom, un seul est visible, sans message ; en coupant l'un des deux plugins (`--settings '{"enabledPlugins":{"code@<autre catalogue>":false}}'`), c'est l'autre qui apparaît. Essai avec un faux catalogue en portée `local`, dans un dossier jetable, retiré ensuite.
- Dépôt privé : Claude Code clone avec les accès Git déjà en place, sans rien demander (SSH sans phrase secrète, ou `gh auth login` puis `gh auth setup-git`). Sur le poste de Gabriel, `claude plugin marketplace add GoodFood-Alexis-Lukas-Gabriel/goodfood@<branche>` clone par SSH. Pour tester un poste : `git -c core.askPass= ls-remote <url>`.
- Les chemins relatifs du catalogue partent de sa racine : `./claude-plugins/code` se résout depuis la racine, même si le fichier est dans `.claude-plugin/`. Essayé avec une source « dossier ». Une source `file://` est refusée par `marketplace add`.
- Une source `github` se limite à quelques dossiers avec `sparsePaths`, et suit la branche par défaut si `ref` est absent.

Sources (Context7, 18/12/2026) : plugins/install, « Add a private marketplace » ; plugins/marketplace-reference, « Relative path plugin source » (« The path resolves from the marketplace root ») et « Fields by type » ; plugins/loading, « Name conflicts » (ne traite pas deux catalogues).

Retenu le 18/12 : un catalogue `goodfood` dans le dépôt, déclaré en source `github` sur la branche `dev`, avec `sparsePaths`. D'abord à la racine (`.claude-plugin/marketplace.json`, plugins dans `claude-plugins/`), puis rangé le même jour dans `.claude/marketplace/` pour n'avoir qu'un dossier : champ `path` vers `.claude/marketplace/.claude-plugin/marketplace.json`. Piège mesuré le 18/12 : avec une source `github` et un `path`, les chemins relatifs des plugins partent de la racine du dépôt cloné, pas du dossier qui contient `.claude-plugin/` comme le dit la doc (plugins/marketplace-reference, « Marketplace file ») ; `./plugins/code` donnait « Source path does not exist: …/marketplaces/goodfood/plugins/code ». Les entrées s'écrivent donc `./.claude/marketplace/plugins/<plugin>`. Essayé en portée `local` depuis la copie de travail : la validation passe et une séance charge les 14 skills et les 3 agents. Une copie à plat dans `.claude/skills/` a été essayée puis abandonnée : un sous-dossier de `.claude/skills/` n'est pas trouvé, donc pas de rangement par famille, et les noms et chemins devaient être adaptés. Dans un skill de projet, `${CLAUDE_PLUGIN_ROOT}` n'est pas remplacé ; `${CLAUDE_PROJECT_DIR}` et `${CLAUDE_SKILL_DIR}` le sont, dans le texte et dans les règles Bash de `allowed-tools` (skills, « Available string substitutions »).

## Réponse (chargement des fichiers d'instructions, 19/12/2026)

Question : pour garder les conventions de chaque module dans son `CLAUDE.md` (GF-86), quand Claude Code charge-t-il un `CLAUDE.md` de sous-dossier et une rule, et un sous-agent les reçoit-il ?

- Un `CLAUDE.md` de sous-dossier (par exemple `services/catalog-service/CLAUDE.md`) ne se charge pas au lancement, mais une fois que Claude lit, écrit ou modifie un fichier de ce dossier.
- Une rule sans `paths` se charge au lancement ; une rule avec `paths`, quand Claude lit, écrit ou modifie un fichier qui correspond.
- Un sous-agent démarre avec les `CLAUDE.md` du projet, sauf s'il met `omitClaudeMd: true` ; les agents intégrés Explore, Plan et web-fetch démarrent sans. Rien n'est dit à part pour les agents fournis par un plugin.

Sources (lues par un sous-agent le 19/12/2026) :
- https://code.claude.com/docs/en/memory, « Choose where to put CLAUDE.md files » : « Files in subdirectories load on demand. » ; « How CLAUDE.md files load » : « Claude Code loads each one once Claude reads, writes, or edits another file in that subdirectory. » ; « Set up rules » : « Rules without `paths` frontmatter are loaded at launch » ; « Path-specific rules » : « A path-scoped rule loads when Claude uses the Read, Write, or Edit tool on a matching file. »
- https://code.claude.com/docs/en/sub-agents, champ `omitClaudeMd` : « Set to `true` to start this subagent without the user, project, and local CLAUDE.md files in its initial context » ; « Explore and Plan start without your CLAUDE.md files ».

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
- Chargement des fichiers d'instructions (19/12) : la fin de la page des sous-agents, d'abord lue en résumé, a été relue en entier par un second sous-agent le même jour ; elle ne dit rien à part des agents de plugin. Pas d'essai : qu'un agent de plugin reçoive le `CLAUDE.md` du projet, et avec lui ses imports, est `DÉDUIT` du champ `omitClaudeMd`.
- Les limites de Context7 sans clé ne sont écrites nulle part.
- La page d'Atlassian sur le passage de la v1 à la v2 n'a pas été relue.
- Règle `ask` contre `allow` (13/12) : pas d'essai jetable ; la demande vue en séance concorde avec la doc. Le passage de hooks.md sur `permissionDecision` n'a été lu qu'en résumé ; la citation sur les hooks vient de permissions.md.

## Pourra resservir pour

- Les réglages partagés de Claude Code, et le paquet de plugins pour l'équipe (`enabledPlugins`, `extraKnownMarketplaces`).
- Le `CLAUDE.md` de chaque module et les rules : quand ils se chargent, et si un sous-agent les reçoit.
- Les secrets Stripe et Mailjet (GF-47 et GF-62 dans `docs/cadrage-poc.md`).
- La politique de sécurité du SI notée par la grille.
