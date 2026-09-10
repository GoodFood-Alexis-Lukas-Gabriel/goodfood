# Installation et utilisation des cinq ajouts IA

Préparation du 10 septembre 2026 pour Codex et Claude Code. Ouvrir **`goodfood/`**
comme projet : les fichiers ci-dessous appartiennent à ce dépôt. Aucune
configuration personnelle ni aucun compte d'un membre n'a été modifié.

Pour GitHub et Jira, voir le [guide de connexion dédié](connexion-git-jira.md).
Le serveur Atlassian est également déclaré dans les configurations partagées ;
son OAuth personnel reste à effectuer dans chaque assistant.

## État réel

| Ajout | Préparation effectuée | Vérification restante |
|---|---|---|
| Context7 | Serveur HTTP déclaré pour les deux assistants. Initialisation MCP anonyme : HTTP 200, serveur Context7 4.0.7. | Vérifier sa présence et une recherche documentaire dans chaque assistant ; le test de connexion ne prouve pas les quotas ni chaque bibliothèque. |
| systematic-debugging | Adaptation locale du skill Superpowers, source et licence MIT conservées ; structure validée. | Essai sur une erreur réelle ou un scénario fictif explicitement présenté comme tel. |
| goodfood-review | Skill maison créé, entrée pour chaque outil, structure validée. | Revue d'un diff réel avec contrôle humain des conclusions. |
| goodfood-oral | Skill maison créé, entrée pour chaque outil, structure validée. | Séance interactive pour vérifier l'attente entre question et correction. |
| Playwright MCP | Configuration préparée pour `@playwright/mcp@0.0.80`, session isolée et navigateur sans fenêtre. | Démarrage et navigation non testés : Node.js/npm/npx absents de cette session. |

Les trois skills sont dans `.agents/skills/`. Les entrées `.claude/skills/`
contiennent leur description et renvoient au contenu partagé. Elles évitent les
liens symboliques et la duplication des procédures. Lors d'un ajout, maintenir
les descriptions des deux entrées ensemble ; les règles restent dans la source
`.agents/skills/<nom>/SKILL.md`.

## Codex : activation dans le projet

La configuration partagée est [.codex/config.toml](../.codex/config.toml).
Codex charge cette configuration pour les projets approuvés. Ouvrir le dépôt,
suivre si nécessaire le dialogue de confiance de l'outil, puis redémarrer la
session. Consulter `/mcp` dans le terminal Codex, ou la liste des serveurs MCP
de l'extension. Le chargement peut dépendre des règles de l'environnement hôte.
[Documentation Codex MCP](https://learn.chatgpt.com/docs/extend/mcp?surface=cli).

Les skills locaux seront disponibles au prochain tour si l'hôte actualise leur
découverte ; sinon ouvrir une nouvelle session depuis `goodfood/`. Vérifier
la présence des trois noms, puis essayer :

```text
$goodfood-review Relis mon diff local sans modifier les fichiers.
$goodfood-oral Entraîne-moi sur la gateway : une question à la fois.
$systematic-debugging Aide-moi à diagnostiquer cette erreur, sans modifier les fichiers : …
```

## Claude Code : activation sur les deux autres postes

Ouvrir le dépôt contenant [.mcp.json](../.mcp.json), les `CLAUDE.md` et
`.claude/skills/`. Les entrées sont partagées via Git une fois ces fichiers
committés et transmis à l'équipe. Dans Claude Code, accepter les serveurs de
projet lorsque son dialogue les présente, puis vérifier `/mcp` et les skills.
Cette étape vient du mécanisme d'approbation de `.mcp.json` de Claude Code ;
aucun contournement des permissions n'est configuré.
[Documentation MCP](https://code.claude.com/docs/en/mcp#project-scope).

```text
/goodfood-review Relis mon diff local sans modifier les fichiers.
/goodfood-oral Entraîne-moi sur l'idempotence : une question à la fois.
/systematic-debugging Diagnostique et corrige cette erreur : …
```

Les skills de projet sont découverts dans `.claude/skills/`. Les deux skills
maison restent en lecture seule dans leur usage normal : revoir ou interroger
ne signifie pas modifier. La correction explicitement demandée utilise le
profil Claude Code de l'équipe. [Documentation des skills](https://code.claude.com/docs/en/skills).

## Context7 : usage et clé facultative

La configuration utilise `https://mcp.context7.com/mcp` sans secret. Demander :

```text
Utilise Context7 pour vérifier la configuration JWT pour les versions réellement
déclarées dans la gateway. Si elles ne sont pas définies, demande-les-moi.
Cite la documentation utilisée et explique les paramètres, sans modifier les fichiers.
```

Le serveur expose la recherche de bibliothèque et la consultation de sa
documentation. Une clé personnelle est recommandée par l'éditeur pour des
quotas supérieurs, mais n'était pas nécessaire au test d'initialisation.
Si un appel échoue pour authentification ou quota, le signaler ; ne pas prétendre
avoir consulté la documentation. [Source Context7](https://github.com/upstash/context7).

Pour utiliser ultérieurement une clé personnelle, la fournir dans l'environnement
local de l'assistant, jamais dans le chat ou Git. Dans Codex, la configuration
du serveur accepte `bearer_token_env_var = "CONTEXT7_API_KEY"`. Dans Claude Code,
un en-tête `Authorization` peut référencer `Bearer ${CONTEXT7_API_KEY}` dans la
configuration MCP. N'ajouter cette option que sur un environnement où la variable
est effectivement définie ; la configuration partagée fonctionne sans elle.

## Playwright : terminer la préparation sur chaque poste

Le package épinglé exige Node.js 18 minimum selon ses métadonnées ; utiliser
une version Node maintenue compatible, avec npm/npx disponibles dans le PATH
de l'assistant. Vérifier depuis le terminal qui lance l'outil :

```bash
node --version
npm --version
npx --version
npx -y @playwright/mcp@0.0.80 --help
```

La dernière commande télécharge le package si nécessaire et vérifie son lancement.
La configuration des deux assistants démarre ensuite le serveur automatiquement
via `npx`. Le navigateur fonctionne en mode `--headless --isolated`, sans
réutiliser les sessions personnelles. S'il manque un navigateur ou une dépendance
système, utiliser l'indication du serveur adaptée au poste ; demander l'OS et
l'erreur avant de proposer une installation système.
[Source Playwright MCP](https://github.com/microsoft/playwright-mcp).

Premier essai après apparition du serveur dans `/mcp` :

```text
Utilise Playwright pour ouvrir about:blank et indique si le navigateur démarre.
```

Ensuite, lorsque React est démarré, fournir son URL réelle et les données de
démonstration, puis demander le parcours précis à vérifier. Ne pas inventer un
port ou prétendre que le navigateur valide le mobile natif. Les tests de parcours
avec commande/paiement utilisent uniquement les données de démo et providers
Sandbox/Mock. Le pilote navigateur ne remplace pas les tests automatisés du dépôt.

## Origine et entretien du skill communautaire

Source téléchargée avec Skill Installer :
[obra/superpowers — systematic-debugging](https://github.com/obra/superpowers/tree/b36e0829c6d0140e93cfef2ca599b1b07d4a7797/skills/systematic-debugging).
Révision épinglée : `b36e0829c6d0140e93cfef2ca599b1b07d4a7797`.
La [licence MIT](../.agents/skills/systematic-debugging/LICENSE) est conservée.

Adaptations GoodFood : français, profils d'intervention des deux assistants,
priorité aux docs actuelles, diagnostic proportionné, suppression des exemples
affichant des variables sensibles, et suppression des dépendances aux autres
skills/scripts du pack. Les quatre phases restent investigation, comparaison,
hypothèse et vérification du correctif. Les échecs répétés ne sont pas considérés
comme une preuve automatique de mauvaise architecture.

La version locale est donc **une adaptation**, pas une copie intégrale du pack.
Pour la mettre à jour, comparer la nouvelle source à cette révision, relire les
écarts pédagogiques et conserver la licence. Ne pas l'écraser automatiquement.

## Vérification de comportement et retrait

Scénarios à essayer dans les deux outils :

- Revue sans diff identifiable : demander le périmètre, ne pas inventer de défaut.
- Oral sur la Saga : poser une question et attendre avant de corriger.
- Diagnostic sans sortie d'erreur : demander les éléments nécessaires.
- Diagnostic dans Codex sans autorisation d'édition : conseils sans fichier modifié.
- Correction demandée dans Claude Code : appliquer le correctif si les faits suffisent.
- Archive contradictoire : conserver la priorité des docs actuelles.

La validation de structure des skills ne démontre pas ces comportements ; ils
restent à observer en séance. Aucun agent secondaire n'a été lancé pour les simuler.

Pour retirer un skill, retirer ses deux dossiers `.agents/skills/<nom>` et
`.claude/skills/<nom>`. Pour retirer un MCP, retirer son entrée des deux fichiers
de configuration, puis redémarrer les assistants. Cela ne désinstalle pas les
packages éventuellement téléchargés dans le cache npm du poste.
