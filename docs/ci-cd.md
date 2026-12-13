# CI/CD GoodFood

Chaîne CI/CD du POC, conforme au [cadrage](cadrage-poc.md), aux
[exigences de qualité](qualite-exploitation.md), à la
[stratégie de tests](test-strategy.md) et aux règles de
[pilotage du projet](pilotage-soutenance.md).
Solution retenue : **GitHub Actions**.

## Workflows

| Fichier | Déclencheurs | Rôle |
|---|---|---|
| `.github/workflows/ci.yml` | push `dev` et `main`, PR, manuel | Détecte les modules du monorepo selon son [organisation](architecture-technique.md#7-organisation-du-repository), par fichier de build et non par nom, puis exécute `build`, `test` et `lint` par stack (Maven/Gradle, .NET, Node). Publie les rapports de test. Job final **`ci-gate`** = check unique à exiger. |
| `.github/workflows/security.yml` | push `dev` et `main`, PR, manuel, hebdo | **`secrets`** : Gitleaks sur l'historique complet. **`dependencies`** : Trivy fs (vuln + secrets + misconfig, échec sur CRITICAL/HIGH) + SARIF. Pas de `dependency-review` : il demande GitHub Code Security sur un dépôt privé, et Trivy bloque déjà les mêmes failles ([recherche](recherches/ci-scanner-actions.md)). |
| `.github/workflows/sonar.yml` | push `dev`, PR vers `dev`, manuel | Analyse SonarQube/SonarCloud Java + C# + JS/TS, **Quality Gate bloquant** (`sonar.qualitygate.wait=true`). Auto-skip tant que `SONAR_TOKEN` est absent. |
| `.github/workflows/cd.yml` | push `dev` et `main`, tags `v*`, manuel | **`images`** : build + push GHCR par service ayant un `Dockerfile`, puis scan Trivy de l'image. Étiquettes : la branche (`dev`, `main`), le commit, la version du tag ; `latest` ne suit que `main`. Les images `dev` servent à la recette ([livret Scrum](livret-scrum.md), D-11). **`deploy-minikube`** : Minikube jetable + `helm upgrade --install` + `kubectl get pods,svc,hpa` + smoke `tests/end-to-end/run.sh`. |
| `.github/workflows/demo-failure.yml` | manuel (choix du scénario) | Scénario d'échec pour la [soutenance](pilotage-soutenance.md#5-préparation-de-la-soutenance) : test rouge, Quality Gate, dépendance vulnérable, secret détecté, rollout échoué. |
| `.github/dependabot.yml` | planifié | Mises à jour de dépendances : github-actions, docker, maven, nuget, npm. |

Sonar (un projet par module, branche principale `dev`, outil d'analyse par langage, extension dans l'IDE) : voir [sonar.md](sonar.md).

### Scénario de réussite et scénario d'échec

- **Réussite** : ouvrir une PR → `ci-gate`, `secrets`, `dependencies` verts → merge autorisé.
- **Échec** : Actions → *Demo - failure scenarios* → *Run workflow* → choisir le scénario. Le run passe au rouge avec un message explicite.

## Configuration requise du dépôt

### 1. Secrets et variables (Settings → Secrets and variables → Actions)

| Nom | Type | Requis | Usage |
|---|---|---|---|
| `SONAR_TOKEN` | secret | pour la Quality Gate | Auth Sonar. Sans lui, `sonar.yml` se met en warning. |
| `SONAR_HOST_URL` | variable | si SonarQube auto-hébergé | Vide ⇒ SonarCloud. |
| `GITHUB_TOKEN` | fourni | — | Push GHCR, commentaires PR (aucune action requise). |
| `GITLEAKS_LICENSE` | secret | oui (le dépôt appartient à une organisation) | Licence gratuite de `gitleaks-action` (gitleaks.io), lue par le job `secrets`. Sans elle, le job échoue. La créer aussi dans *Secrets and variables → Dependabot* : les PR de Dependabot ne voient pas les secrets Actions ([recherche](recherches/ci-scanner-actions.md)). |

Stripe / Mailjet : **non nécessaires en CI** (providers Mock). Les vraies clés vivront dans des Secrets Kubernetes gérés dans l'infrastructure.

### 2. Permissions Actions

Settings → Actions → General :
- *Workflow permissions* : **Read repository contents and packages permissions** (les jobs élèvent `packages: write` localement quand ils poussent une image).
- Packages : le premier push crée `ghcr.io/<owner>/goodfood/<service>` ; le rendre *Internal/Private* selon le besoin.

Settings → Advanced Security :
- *Dependabot alerts* et *Dependabot security updates* : **activés** depuis le 13/12/2026. Les alertes signalent une faille publiée après la fusion, que Trivy ne verrait qu'au passage suivant ; les correctifs ouvrent une PR vers la branche par défaut (`dev`).
- *Dependency graph → Automatic dependency submission* : **désactivé** depuis le 13/12/2026. Il envoie au graphe des dépendances celles qu'on ne voit qu'au build, mais il échoue (contrôle `submit-nuget` rouge) tant qu'aucun module n'existe. À réactiver quand le premier module .NET ou Java existe ([recherche](recherches/ci-scanner-actions.md)).

### 3. Protection de `dev` et `main`

Le rôle de chaque branche (`dev`, recette, passage dans `main`) est décrit dans [pilotage-soutenance.md](pilotage-soutenance.md) §3.

Importer les deux rulesets : Settings → Rules → Rulesets → *New ruleset* → *Import a ruleset* → `.github/rulesets/dev-branch-ruleset.json`, puis `.github/rulesets/main-branch-ruleset.json`.
Les deux imposent : PR obligatoire, ≥ 1 review, review CODEOWNERS, pas de force-push/suppression, et les checks requis `ci-gate` + `secrets` + `dependencies`. Ils diffèrent sur la fusion : squash seul vers `dev` (historique linéaire), commit de fusion seul vers `main`, pour y garder les commits des stories et leurs auteurs ([recherche](recherches/github-merge-methods.md)).

Ajouter `sonar` à la liste `required_status_checks` des deux rulesets une fois `SONAR_TOKEN` configuré.

Settings → General :
- *Default branch* : `dev` ;
- *Pull Requests* : cocher **Allow merge commits** et **Allow squash merging**, décocher **Allow rebase merging** ; cocher **Automatically delete head branches** (la règle `deletion` des rulesets empêche cette suppression pour `dev` et `main`).

### 4. CODEOWNERS

`.github/CODEOWNERS` référence des équipes fictives (`@goodfood/*`). Les remplacer par de vrais `@utilisateurs` ou `@org/team`, sinon la règle *require code owner review* bloque toutes les PR.

## Ajout d'un service dans la chaîne

Aucune modification des workflows n'est nécessaire. Il suffit que le dossier du service contienne :

- un fichier de build reconnu : `pom.xml`, `build.gradle*`, `*.csproj`/`*.sln`, ou `package.json` ;
- un `Dockerfile` (pour être livré par `cd.yml`) ;
- des tests produisant du JUnit XML / TRX ;
- à terme, un chart sous `infra/helm` référencé par l'umbrella.

Vérifier la détection en local : `bash .github/scripts/detect-modules.sh` (nécessite `jq` + Git Bash sous Windows).

Brancher la couverture : décommenter les lignes `sonar.coverage.*` dans `sonar-project.properties` et publier les rapports depuis `ci.yml`.

## Points ouverts

La consigne écrite demande **deux solutions CI/CD**. GitHub Actions est la principale.
Pour la seconde, au choix de l'équipe :

1. **GitLab CI** miroir (`.gitlab-ci.yml`) sur un miroir du dépôt — recouvre build/test/scan/deploy.
2. **Jenkins** (`Jenkinsfile`) déployé dans Minikube — cohérent avec la démo Kubernetes.
3. Faire **valider par l'intervenant** qu'une seule solution suffit et le tracer dans le livret Scrum.

## Références d'actions à surveiller

`aquasecurity/trivy-action@v0.36.0` (avec le `v` : les tags sans `v` ont été supprimés après l'attaque de mars 2026, voir [recherche](recherches/ci-scanner-actions.md)), `medyagh/setup-minikube@latest`, `SonarSource/sonarqube-scan-action@v6` (la v5 a une faille d'injection par `args`, GHSA-5xq9-5g24-4g6f), `mikepenz/action-junit-report@v4` — vérifier/épingler les versions lors de la mise en place (Dependabot `github-actions` s'en charge ensuite).
