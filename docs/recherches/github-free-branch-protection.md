# Protéger une branche avec l'offre GitHub Free (dépôt privé d'une organisation)

## Question

Date : 2026-12-20. Ce que GitHub permet sur `goodfood`, dépôt privé de l'organisation `GoodFood-Alexis-Lukas-Gabriel`, pour garder une branche : ruleset, protection de branche, contrôles requis, approbation par les propriétaires du code (`CODEOWNERS`). Question posée en préparant la fusion de #12 (GF-26), dont la doc dit que le contrôle `jira-key` est « requis dans le ruleset `main` » et que `CODEOWNERS` « impose l'approbation d'un autre développeur ». Complétée le même jour pour régler les rulesets de `dev`, de `main` et des tags `v*` comme si l'offre les appliquait (décision du 20/12, `docs/consignes-et-decisions.md`).

## Réponse

**Depuis le 25/12/2026, le dépôt est public et GitHub applique les rulesets et `CODEOWNERS`.** Ce qui a changé ce jour-là :

- `dev` et `main` sont marquées comme protégées, et l'API liste les règles de `dev`. Un contrôle exigé qui n'est pas vert bloque la fusion : vu sur #59, avec un `jira-key` annulé.
- GitHub demande une relecture aux trois membres sur les PR ouvertes depuis (#70), pas sur celles d'avant (#59).
- Personne ne passe outre, admins compris : un ruleset n'a d'exception que pour les personnes de sa *Bypass list*, et les nôtres sont vides. Une exception vaut pour toutes les règles du ruleset, pas pour une seule ; elle peut se limiter aux PR (« For pull requests only »).
- « Commits signés » bloque aussi une fusion en squash : GitHub contrôle les commits de la branche, pas seulement celui qu'il crée. Aucun poste de l'équipe ne signe ses commits, d'où son retrait sur `dev`.

Ce qui suit décrit le dépôt privé, le 20/12/2026.

- L'organisation est sur l'offre `free` et le dépôt est privé. Sur un dépôt privé, rulesets, protection de branche et `CODEOWNERS` demandent l'offre Pro, Team ou Enterprise ; sur un dépôt public, l'offre Free suffit.
- L'API REST refuse de créer (19/12) et même de lister (20/12) les rulesets de ce dépôt. L'API GraphQL les lit : c'est elle qui permet de vérifier qu'un ruleset existe.
- Les trois rulesets ont été créés le 20/12 en important les fichiers de `.github/rulesets/`. GraphQL les relit identiques aux fichiers, sauf sur la revue `CODEOWNERS` : l'écran d'un ruleset n'a pas cette case sur notre offre (il propose de nommer des relecteurs), et l'import l'a perdue. GitHub marque `dev` et `main` comme non protégées et refuse de lister les règles qui s'appliquent à `dev`.
- Sans ruleset appliqué, aucun contrôle n'est requis : un contrôle rouge (`jira-key`, `ci-gate`…) se voit sur la PR mais n'empêche pas la fusion (déduit : les contrôles requis sont une règle de ruleset ou de protection de branche).
- `CODEOWNERS` n'est pas appliqué : GitHub ne demande aucune relecture et ne rend aucune approbation obligatoire. L'auteur d'une PR ne peut pas approuver la sienne.
- Pour que les rulesets marchent avec la décision D-10 (squash vers `dev`, commit de fusion de `dev` vers `main`), si une offre les appliquait :
  - `main` n'exige ni historique linéaire, qui refuse les commits de fusion, ni branche à jour : après un commit de fusion, `main` a un commit que `dev` n'a pas, et la PR `dev` → `main` suivante resterait « à mettre à jour » ;
  - `main` n'exige pas `sonar`, que `sonar.yml` ne lance que pour `dev` et les PR qui la visent. Sur `dev`, les PR de Dependabot passent `sonar` : elles lisent la variable `SONAR_ORGANIZATION` ;
  - les commits signés ne gênent pas les fusions : GitHub signe les commits qu'il crée en fusionnant ;
  - la suppression automatique des branches après fusion ne touche pas `dev`, branche par défaut. Si `dev` était supprimée, GitHub reciblerait vers `main` les PR ouvertes qui la visent.
- Indisponibles hors Enterprise, ou qui bloqueraient toute PR : règles de métadonnées (motif `GF-` imposé aux commits), file de fusion, workflows obligatoires, déploiements requis (le dépôt n'a aucun environnement), résultats de code scanning (absent sur un dépôt privé Free).

## Sources

- Doc GitHub, source du dépôt `github/docs` lue le 20/12 avec `gh api` :
  - `data/reusables/gated-features/repo-rules.md` : « Rulesets are available in public repositories with GitHub Free and GitHub Free for organizations, and in public and private repositories with GitHub Pro, GitHub Team, and GitHub Enterprise Cloud » ; même règle dans `protected-branches.md` et `code-owners.md` ;
  - `data/reusables/repositories/request-changes-tips.md` : « Pull request authors cannot approve their own pull requests » ;
  - `available-rules-for-rulesets.md` : l'historique linéaire « prevents collaborators from pushing merge commits » ; les règles de métadonnées sont réservées à Enterprise (`data/features/repo-rules-enterprise.yml`) ;
  - `managing-branches-within-your-repository.md` : « If the branch you want to delete is the repository's default branch, choose a new default branch first » ;
  - `data/reusables/pull_requests/retargeted-on-branch-deletion.md` : une branche supprimée après la fusion de sa PR fait recibler les PR ouvertes qui la visaient vers la base de la PR fusionnée.
- [About code owners](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/about-code-owners) (lu le 20/12) : les propriétaires ne sont pas demandés en relecture sur une PR en brouillon ; leur approbation n'est obligatoire que si des revues sont requises.
- API GitHub, 20/12 : `gh api orgs/GoodFood-Alexis-Lukas-Gabriel --jq .plan.name` renvoie `free` ; la liste REST des rulesets répond 403 « Upgrade to GitHub Pro or make this repository public to enable this feature. » ; la requête GraphQL `repository.rulesets` répond `totalCount: 0`.
- Essai du 19/12 : création d'un ruleset et d'une protection de branche sur ce dépôt, refusée (403).
- PR #15, ouverte hors brouillon le 20/12 avec `CODEOWNERS` dans `dev` : aucune demande de relecture, aucun événement.
- PR #13 de Dependabot, run 50546934755 du job `sonar` (19/12) : « Organization key: goodfood-cesi-2026 », « QUALITY GATE STATUS: PASSED ». Les échecs de `sonar` sur #1 et #2 datent d'avant la correction de `sonar.yml` (#11).
- Rulesets créés le 20/12 : la requête GraphQL `repository.rulesets` en rend 3, comparés aux fichiers champ par champ ; `gh api repos/GoodFood-Alexis-Lukas-Gabriel/goodfood/branches/dev` (et `main`) répond `protected: false` ; `gh api repos/GoodFood-Alexis-Lukas-Gabriel/goodfood/rules/branches/dev` répond 403 « Upgrade to GitHub Pro or make this repository public to enable this feature. »
- `gh api repos/GoodFood-Alexis-Lukas-Gabriel/goodfood/commits?sha=dev`, 20/12 : les 7 commits de `dev` absents de `main` sont des fusions faites par GitHub, avec une signature `verified` (`valid`).
- API GitHub, 25/12/2026, dépôt public : `branches/dev` et `branches/main` répondent `protected: true` ; `rules/branches/dev` rend cinq règles ; `pulls/70/requested_reviewers` rend les trois membres, `pulls/59/requested_reviewers` une liste vide.
- Doc GitHub, source lue le 25/12/2026 : `data/reusables/repositories/required-signed-commits.md` (« unsigned commits on the head branch can block a squash merge, even though GitHub would sign the final squash commit ») ; `rulesets-branch-tag-bypass-optional-step.md`, même dossier (« For pull requests only »).

## Limites

- L'interface laisse créer un ruleset en prévenant qu'il ne sera pas appliqué (vu par Gabriel le 20/12). Cet avertissement n'est pas dans la doc : cherché dans `github/docs` le 20/12, sans résultat.
- La doc décrit une limite du nombre de branches et de tags modifiés par push, qui bloque aussi `git push --mirror` (Settings → General → *Pushes*, en préversion publique, page `managing-the-push-policy-for-your-repository.md` modifiée le 17/06/2026). Elle n'apparaît pas dans l'interface de ce dépôt (20/12) : cause inconnue, aucune autre page n'en parle.
- Aucune PR n'est encore passée dans `main` avec les rulesets appliqués : la branche à jour impossible sur `main` est déduite du fonctionnement de Git, et le maintien de `dev` à la suppression automatique est déduit de la règle sur la suppression manuelle de la branche par défaut.
- Les offres et la doc de GitHub changent : relire les pages avant de s'appuyer sur cette note.

## Pourra resservir pour

- GF-26 : `docs/ci-cd.md` §3 et §4, `docs/pilotage-soutenance.md` (garde-fous), `.github/CODEOWNERS`, la limite DL-06 du livret.
- Un choix d'offre GitHub, ou un dépôt rendu public, si l'équipe veut des contrôles qui bloquent la fusion.
