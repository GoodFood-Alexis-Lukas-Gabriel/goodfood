# Attaques de la chaîne d'approvisionnement par les actions de la CI

## Question

20/12/2026. Nos workflows appellent 17 actions que nous n'avons pas écrites, chacune par un tag. On a décidé de les figer avec le fichier de verrouillage de GitHub (ligne « Actions de la CI » de [consignes-et-decisions.md](../consignes-et-decisions.md)). Cette note garde pourquoi, pour pouvoir l'expliquer à l'oral : quelles attaques de la chaîne d'approvisionnement (*supply chain*) passent par la CI et ses actions, avec des cas réels, et ce que chaque protection bloque ou laisse passer.

## Réponse

### En bref, pour l'oral

- Une ligne comme `uses: aquasecurity/trivy-action@v0.36.0` lance, à chaque run, le code vers lequel ce tag pointe ce jour-là, avec les droits et les secrets du job. Le tag appartient à l'auteur de l'action : s'il bouge, notre CI lance un autre code alors que notre dépôt n'a pas changé.
- C'est arrivé à `trivy-action`, l'action de scan de notre CI. Le 19/03/2026, un attaquant a déplacé 76 de ses 77 tags vers un code qui lisait la mémoire du runner pour y prendre les secrets, puis les envoyait à `scan.aquasecurtiy.org`, un domaine qui imite celui de l'éditeur, Aqua. L'attaque a duré environ 12 heures.
- L'attaquant avait volé, le 28/02/2026, un jeton du robot `aqua-bot` par un workflow d'Aqua (d'après Snyk). Aqua avait ensuite changé ses secrets, mais sans les révoquer tous en même temps (avis de sécurité). Avec le classement de l'OWASP ci-dessous, on y lit trois risques à la suite : une pipeline empoisonnée, des secrets mal gardés, puis une dépendance piégée pour tous les utilisateurs de l'action.
- Notre réponse : le fichier de verrouillage fige chaque action, et les actions qu'elle appelle, sur un commit précis. Au lancement, GitHub refuse un commit qui n'existe que dans un fork. Dependabot met le fichier à jour dans ses PR. Essayé chez nous le 20/12/2026 : une ligne `uses:` changée sans mettre le fichier à jour, et GitHub refuse de lancer le workflow.

### Les types d'attaques

L'OWASP classe les risques de la CI/CD dans son *Top 10 CI/CD Security Risks*. Quatre touchent les actions et la pipeline :
- CICD-SEC-3, *Dependency Chain Abuse* : une dépendance piégée, ici une action ;
- CICD-SEC-4, *Poisoned Pipeline Execution (PPE)* : faire exécuter son code par la pipeline ;
- CICD-SEC-6, *Insufficient Credential Hygiene* : des secrets mal gardés ;
- CICD-SEC-8, *Ungoverned Usage of 3rd Party Services* : des services tiers utilisés sans contrôle.

| Type | Ce qui se passe | Cas réels | Ce qui protège |
|---|---|---|---|
| Tag déplacé | L'auteur de l'action, ou quelqu'un qui a son compte, fait pointer un tag existant vers un autre code. | `trivy-action`, 19/03/2026 (ci-dessus). `tj-actions/changed-files`, 14/03/2025 : tous ses tags pointent vers un commit qui écrit les secrets dans le journal du workflow ; environ 23 000 dépôts l'utilisaient ; repéré par l'outil Harden-Runner de StepSecurity. | Un SHA ou le fichier de verrouillage : un commit ne bouge pas. D'après Wiz, ceux qui épinglaient `tj-actions` par SHA n'étaient pas touchés, sauf s'ils étaient passés à un SHA piégé pendant l'attaque. |
| Action appelée par une action | Notre action est saine, mais elle en appelle une autre par un tag, et c'est celle-là qui est piégée. | `reviewdog/action-setup@v1`, 11/03/2025 de 18:42 à 20:31 UTC : les actions reviewdog qui l'appellent étaient touchées « regardless of version or pinning method ». D'après Unit 42, c'est par là que `tj-actions` est tombé : SpotBugs, puis reviewdog, puis `tj-actions/eslint-changed-files`, puis `tj-actions/changed-files`, avec Coinbase pour cible de départ. Pour Trivy, un SHA de `trivy-action` antérieur au 09/04/2025 restait sain, mais tirait un `setup-trivy` piégé pendant l'attaque. | Le fichier de verrouillage, qui fige aussi ces actions-là. Un SHA écrit dans notre workflow ne les fige pas. |
| Commit venu d'un fork (*imposter commit*) | Un dépôt et ses forks partagent leurs commits : un SHA de fork se lit à travers le dépôt d'origine. Épingler ce SHA lance le code du fork. | Décrit par Chainguard le 08/03/2023. Sur un tel commit, GitHub affiche « This commit does not belong to any branch on this repository, and may belong to a fork outside of the repository » ; vu sur un commit piégé de Trivy (StepSecurity). | Le fichier de verrouillage : au lancement, un commit qui n'existe que dans un fork est refusé. Un SHA écrit à la main n'est pas vérifié. |
| Pipeline empoisonnée (PPE) | Un workflow exécute une entrée que l'attaquant choisit (titre de PR, nom de branche), souvent sous `pull_request_target`, qui donne les secrets du dépôt à une PR venue d'un fork. | Ultralytics, décembre 2024 : un nom de branche piégé, puis la version PyPI 8.3.41 avec un mineur de cryptomonnaie ; un cache empoisonné est très probable. Nx, août 2025 : un titre de PR comme `$(echo "You've been compromised")` était exécuté ; le jeton npm volé a servi à publier des versions piégées. Trivy, 28/02/2026, d'après Snyk. | Pas de `pull_request_target` ; une entrée non fiable passe par une variable d'environnement, jamais dans le texte du script. Le fichier de verrouillage n'y change rien. |
| Compte ou jeton volé | Le jeton d'un mainteneur ou d'un robot sert à publier une version piégée ou à pousser un workflow. | Les cas ci-dessus. GhostAction, 02/09/2025 : un compte de mainteneur compromis pousse un workflow qui envoie les secrets ailleurs ; 327 utilisateurs, 817 dépôts, 3 325 secrets volés (GitGuardian). | Chez l'auteur : des jetons courts et limités, une rotation complète. Chez nous : le fichier de verrouillage, contre la version piégée qui en sort. |
| Nom trompeur ou nom repris | Une action au nom presque identique (*typosquatting*), ou un nom de compte supprimé que l'attaquant reprend (*repo-jacking*). | Démontré par des chercheurs (Orca en 2024, Palo Alto Networks) ; aucun cas malveillant documenté trouvé. | La liste des actions permises. |
| Script ou paquet piégé dans le build | Un paquet npm ou PyPI, ou un script téléchargé, vole les secrets de la CI. | Codecov, avril 2021 : le script d'envoi modifié récupérait les variables d'environnement de la CI ; un client l'a vu en comparant son empreinte SHA256 avec celle publiée. | Hors du fichier de verrouillage : Trivy (failles connues), Dependabot et son délai (`cooldown`). |

### Ce que chaque protection bloque et laisse passer

| Protection | Bloque | Laisse passer |
|---|---|---|
| SHA complet écrit dans chaque `uses:` | Un tag déplacé : pour changer le code, il faudrait fabriquer une collision SHA-1, dit GitHub. | Les actions appelées par l'action ; un SHA venu d'un fork, si personne ne vérifie d'où il vient ; les alertes Dependabot, qui ignorent les actions épinglées par SHA. |
| Fichier de verrouillage (`.github/workflows/actions.lock`) | Un tag déplacé, une action appelée par une action, un commit de fork. Il vaut aussi épinglage par SHA pour l'exigence du dépôt. | Les workflows réutilisables d'un autre dépôt et les actions locales (`./`), que nous n'utilisons pas ; une version piégée que Dependabot propose et qu'on fusionne. |
| Exiger l'épinglage par SHA (réglage du dépôt) | Tout workflow qui utilise une action non épinglée échoue. | Le contenu du commit épinglé, qui peut être piégé. À activer après le fichier de verrouillage, sinon toute la CI échoue. |
| Liste des actions permises | Une action absente de la liste, donc un nom trompeur. Avec le fichier, la liste est comparée aux SHA figés : une entrée par tag ne correspond plus, il faut un motif (`*`) ou le SHA. | Une action permise mais piégée. |
| Jeton `GITHUB_TOKEN` limité (`permissions:`) | Une action piégée ne fait avec le jeton que ce que le job permet, et le jeton expire à la fin du job (6 heures au plus sur les runners de GitHub). | Les autres secrets du job : GitHub prévient qu'une action compromise « would have access to all secrets configured on your repository ». |
| Délai de Dependabot (`cooldown`) | Depuis le 14/07/2026, Dependabot attend 3 jours après la sortie d'une version avant de la proposer : le temps de repérer une version piégée (l'attaque de `trivy-action` a duré environ 12 heures). Les mises à jour de sécurité partent sans attendre. | Une attaque qui dure plus que le délai. |
| Releases immuables (réglage de l'auteur de l'action) | Le tag d'une release reste sur son commit : ni changé ni supprimé. C'est ce qui a protégé `trivy-action` 0.35.0, la seule version épargnée. | Les actions dont l'auteur ne l'a pas activé, et les releases plus anciennes : « Existing releases remain mutable unless you republish them ». |

Par rapport au SHA écrit à la main, le fichier garde un numéro de version dans chaque `uses:` (la commande réécrit `@v3` en `@v3.1.0`) et donne à Dependabot un relevé qu'une machine sait lire. Les alertes Dependabot, qui ne lisent que les numéros de version, devraient donc continuer (`DÉDUIT`, à vérifier à la mise en place).

### Chez nous (état au 20/12/2026)

- 26 lignes `uses:` pour 17 actions : 7 de GitHub, 10 d'autres auteurs. Aucune n'est épinglée par SHA, et `cd.yml` utilise même `medyagh/setup-minikube@latest`.
- Le jeton est en lecture par défaut. Trois jobs ont un droit de plus : `images` (`packages: write`, dans `cd.yml`), `dependencies` (`security-events: write`) et `secrets` (`pull-requests: read`), dans `security.yml`.
- Exemple à raconter : dans le job `images`, `trivy-action` tourne après `docker/login-action`, avec le jeton qui peut publier nos images. Une version piégée de `trivy-action` aurait eu ce jeton à portée (`DÉDUIT` de la phrase de GitHub sur les actions compromises).
- Les secrets lus par les workflows : `SONAR_TOKEN` (`sonar.yml`), `GITLEAKS_LICENSE` (`security.yml`) et le `GITHUB_TOKEN`.
- Aucun workflow n'utilise `pull_request_target` ni `workflow_run`. `pr-lint.yml` passe le titre de la PR et le nom de la branche par des variables d'environnement, comme GitHub le conseille.
- Le dépôt a été créé le 10/09/2026, après l'attaque de `trivy-action` ([ci-scanner-actions.md](ci-scanner-actions.md)).
- Le risque DEV-3 de la [stratégie de tests](../test-strategy.md) prévoit « Chaque action est épinglée par son empreinte (SHA) ; un contrôle en PR le vérifie », et note l'écart d'aujourd'hui : ce contrôle devient le fichier de verrouillage (GF-66).
- Essai du 20/12/2026, sur une branche jetable tirée de celle de GF-66, qui ajoute le fichier : dans `security.yml`, une ligne passe de `actions/checkout@v4.4.0`, la version figée, à `@v4.3.0`, sans que le fichier soit mis à jour. Avant le push, `gh actions-lock --verify-local` signale l'écart (« ref-changed »). Sur GitHub, le lancement à la main est refusé (HTTP 422) et aucun run n'est créé : « failed to parse workflow: Invalid dependency lockfile ".github/workflows/actions.lock": workflow ".github/workflows/security.yml" references actions not present in the lockfile: actions/checkout@v4.3.0 ». Le fichier s'applique donc à notre dépôt privé, sur l'offre Free, malgré l'en-tête « GitHub Enterprise Cloud » de la page de mise en place.

## Sources

- Doc GitHub, lue dans sa source (dépôt `github/docs`) le 20/12/2026 :
  - `content/actions/concepts/security/workflow-dependency-lockfiles.md` : « A workflow dependency lockfile pins a commit SHA to every action your workflows depend on, including transitive dependencies. It doesn't pin calls to reusable workflows » ; « A commit that exists only in a fork, or that's no longer reachable from that branch or tag, is rejected when the workflow runs » ; « A lockfile also satisfies the separate Require actions to be pinned to a full-length commit SHA policy for workflows that are onboarded to it ».
  - `content/actions/how-tos/secure-your-work/lock-workflow-dependencies.md` : en-tête `product: '{% data variables.product.prodname_ghe_cloud %}'` ; Dependabot « also regenerates the matching lockfile entry in the same pull request » ; « Entries pinned to a tag […] no longer match once a workflow is onboarded. Use a wildcard or the full commit SHA instead » ; « a reference such as `octo-org/deploy-action@v3` can become `octo-org/deploy-action@v3.1.0` » ; « The extension never follows or locks a local path action ».
  - `content/actions/reference/security/secure-use.md` : « they would need to generate a SHA-1 collision for a valid Git object payload » ; « a tag can be moved or deleted if a bad actor gains access to the repository storing the action » ; « a compromised action would have access to all secrets configured on your repository, and may be able to use the `GITHUB_TOKEN` to write to the repository » ; « the preferred approach to handling untrusted input is to set the value of the expression to an intermediate environment variable » ; « Dependabot only creates alerts for vulnerable actions that use semantic versioning and will not create alerts for actions pinned to SHA values ».
- Doc GitHub, https://docs.github.com/en/actions/concepts/security/github_token : « The GITHUB_TOKEN expires when the job finishes or after its effective maximum lifetime », 6 heures sur les runners de GitHub.
- Changelog de GitHub :
  - 15/08/2025, https://github.blog/changelog/2025-08-15-github-actions-policy-now-supports-blocking-and-sha-pinning-actions/ : « any workflow that attempts to use an action that isn't pinned will fail ».
  - 14/10/2026, https://github.blog/changelog/2026-10-14-github-actions-workflow-lockfiles-in-public-preview/, et 28/10/2026, https://github.blog/changelog/2026-10-28-github-actions-workflow-lockfiles-are-generally-available : « general availability on GitHub Enterprise Cloud, GitHub Enterprise Cloud with data residency, Team, and Free plans » ; « for actions and their transitive dependencies ». Rien sur les dépôts privés.
  - 14/07/2026, https://github.blog/changelog/2026-07-14-dependabot-version-updates-introduce-default-package-cooldown/ : « Dependabot now waits until a new release has been available on its registry for at least three days » ; « Security updates still open immediately ».
  - 28/10/2025, https://github.blog/changelog/2025-10-28-immutable-releases-are-now-generally-available/ (préversion le 26/08/2025) : « Existing releases remain mutable unless you republish them ». Doc, https://docs.github.com/en/code-security/concepts/supply-chain-security/immutable-releases : « its associated Git tag is locked to a specific commit, cannot be changed, and cannot be deleted while the release exists ».
- OWASP, https://owasp.org/www-project-top-10-ci-cd-security-risks/ : numéros et noms des risques CICD-SEC-3, -4, -6 et -8.
- Trivy :
  - avis GHSA-69fq-xp46-6x23, https://github.com/aquasecurity/trivy/security/advisories/GHSA-69fq-xp46-6x23 : « Dumps `Runner.Worker` process memory via /proc/<pid>/mem to extract secrets » ; « credential rotation was performed but was not atomic (not all credentials were revoked simultaneously) » ; « 0.35.0 is protected by GitHub's immutable releases feature » ; « it would get a malicious setup-trivy, if invoked during the setup-trivy exposure window » ; tags et fenêtre de l'attaque : [ci-scanner-actions.md](ci-scanner-actions.md) ;
  - Snyk, https://snyk.io/articles/trivy-github-actions-supply-chain-compromise/ : « On February 28, hackerbot-claw exploited this workflow to steal an org-scoped Personal Access Token (ORG_REPO_TOKEN) belonging to the aqua-bot service account » ; envoi « to the typosquat domain scan[.]aquasecurtiy[.]org » ;
  - StepSecurity, https://www.stepsecurity.io/blog/trivy-compromised-a-second-time---malicious-v0-69-4-release : message de GitHub sur un commit piégé hors de toute branche.
- tj-actions et reviewdog :
  - Wiz, https://www.wiz.io/blog/github-action-tj-actions-changed-files-supply-chain-attack-cve-2025-30066 : « Customers who were using a hash-pinned version … would not be impacted, unless they had updated to an impacted hash during the exploitation timeframe » ;
  - Unit 42, https://unit42.paloaltonetworks.com/github-actions-supply-chain-attack/ : « tj-actions/changed-files was compromised because it used the tj-actions/eslint-changed-files action, which relied on reviewdog/action-setup as a dependency » ; cible de départ Coinbase ; 23 000 dépôts ; secrets écrits dans le journal du workflow ;
  - StepSecurity, https://www.stepsecurity.io/blog/harden-runner-detection-tj-actions-changed-files-action-is-compromised : détection par Harden-Runner ;
  - avis reviewdog GHSA-qmg3-hpqr-gqvc, https://github.com/reviewdog/reviewdog/security/advisories/GHSA-qmg3-hpqr-gqvc : « compromised March 11, 2025, between 18:42 and 20:31 UTC » ; « Other reviewdog actions that use reviewdog/action-setup@v1 would also be compromised, regardless of version or pinning method ».
- Chainguard (08/03/2023), https://www.chainguard.dev/unchained/what-the-fork-imposter-commits-in-github-actions-and-ci-cd : « Imposter commits are commits that appear to be from a parent repository, but they actually belong to a fork ».
- Ultralytics, https://blog.yossarian.net/2024/12/06/zizmor-ultralytics-injection : « a malicious PyPI release (v8.3.41, now deleted), which contained a crypto miner » ; « this very strongly suggests that the attacker used a poisoned cache ».
- Nx, avis GHSA-cxm3-wv7p-598c, https://github.com/nrwl/nx/security/advisories/GHSA-cxm3-wv7p-598c : « if a PR was opened with a title such as $(echo "You've been compromised") the code would be executed within the workflow ».
- GhostAction, https://blog.gitguardian.com/ghostaction-campaign-3-325-secrets-stolen/ : « affecting 327 GitHub users across 817 repositories … exfiltrated 3,325 secrets ».
- Codecov, https://about.codecov.io/apr-2021-post-mortem/ : « A customer performing SHASUM checking on the Bash Uploader noticed a discrepancy between the SHA256 reported on GitHub and their own calculated SHA256 ».
- Noms trompeurs ou repris : Orca, https://orca.security/resources/blog/typosquatting-in-github-actions/ ; Palo Alto Networks, https://www.paloaltonetworks.com/blog/cloud-security/github-actions-worm-dependencies/.
- Notre dépôt, 20/12/2026 : `uses:`, `permissions:`, `secrets.` et déclencheurs relevés avec `grep` dans `.github/workflows/` ; essai du fichier de verrouillage avec `gh actions-lock --verify-local` et `gh workflow run` (messages cités dans « Chez nous »).

## Limites

- Le fichier de verrouillage n'a été essayé que dans un sens : un lancement à la main refusé (« Chez nous »). Pas encore vus : un run qui passe avec le fichier, qui se verra dans la PR de GF-66, et la réponse de GitHub à un push ou à une PR dont un workflow ne correspond plus au fichier.
- La doc ne dit pas quel message voit un job refusé par la liste des actions permises, ni si cette liste filtre aussi les actions appelées par une action permise.
- Rien n'est écrit sur la disponibilité des releases immuables pour un dépôt privé.
- Le billet d'Aqua sur l'attaque (aquasec.com) est resté bloqué par Cloudflare (403) le 20/12/2026 : les faits sur Trivy viennent de l'avis de sécurité, de Snyk et de StepSecurity. Le vol du jeton le 28/02/2026 par un workflow d'Aqua n'a que Snyk pour source.
- Orca, Palo Alto Networks et Shai-Hulud (paquets npm piégés en 2025, non retenus ici) n'ont été lus que par un outil qui résume les pages. Les chiffres de victimes varient d'une source à l'autre.
- Les autres citations ont été relues mot pour mot sur les pages d'origine le 20/12/2026, par des sous-agents ; leurs rapports, rangés dans un dossier temporaire, s'effaceront.

## Pourra resservir pour

- L'oral : « En bref », l'exemple du job `images` et les deux tableaux.
- GF-66 : mise en place du fichier, liste des actions permises (par motif ou par SHA), puis exigence d'épinglage ; contrôle du risque DEV-3 dans la stratégie de tests.
- Le délai (`cooldown`) de Dependabot, à régler dans sa configuration.
