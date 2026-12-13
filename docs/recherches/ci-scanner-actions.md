# Actions de scan de la CI (Trivy, Gitleaks) et PR Dependabot

## Question

13/12/2026. Les 5 PR ouvertes par Dependabot le 10/09/2026 ont des jobs de CI en échec. Est-ce normal, et est-ce que nos propres PR auront le même problème ? Les journaux des jobs n'ont pas été lus (`gh` n'a pas accès au dépôt) : la réponse vient des fichiers, des dépôts des actions et de la documentation.

## Réponse

- **Les 5 PR Dependabot** mettent à jour une action GitHub chacune, d'une version majeure : `actions/download-artifact` v4 → v8 (`sonar.yml`), `actions/setup-dotnet` v4 → v6 et `actions/setup-java` v4 → v5 (`ci.yml`), `docker/setup-buildx-action` v3 → v4 (`cd.yml`), `gitleaks/gitleaks-action` v2 → v3 (`security.yml`). Elles partent du commit `b35f55f` (10/09/2026) et visent `main`, branche par défaut à cette date.
- **`aquasecurity/trivy-action@0.36.0` n'existe pas.** Le dépôt de l'action n'a que le tag `v0.36.0` (vérifié avec `git ls-remote`). Les jobs qui l'utilisent (`dependencies` dans `security.yml`, scan d'image dans `cd.yml`) ne peuvent donc pas démarrer, sur toutes les branches (DÉDUIT : journaux non lus). Les PR Dependabot utilisent `0.28.0`, absent lui aussi (seul `v0.28.0` existe). Toutes les autres actions des workflows existent à la version indiquée (vérifié le 13/12/2026).
- **Pourquoi ces tags ont disparu** : le 19/03/2026, un attaquant a déplacé 76 des 77 tags de `trivy-action` vers un code qui volait les secrets, pendant environ 12 heures (CVE-2026-33634). Les tags d'origine ont été supprimés puis republiés avec un préfixe `v`. Les versions `0.0.1` à `0.34.2` étaient touchées ; `0.35.0` et suivantes sont protégées par les releases immuables de GitHub. Le dépôt GoodFood a été créé le 10/09/2026, après cette fenêtre.
- **Gitleaks** : le README de `gitleaks-action` dit que `GITLEAKS_LICENSE` est « required for organizations, not required for user accounts » (licence gratuite). Le dépôt appartient à une organisation (vérifié : type `Organization`) et `security.yml` ne passe pas cette variable. Observé sur la PR de GF-66 (13/12/2026) : le job `secrets` échoue (« is an organization. License key is required. Error: 🛑 missing gitleaks license »). Retenu le 13/12/2026 : la licence gratuite, rangée dans le secret `GITLEAKS_LICENSE` (voir `docs/ci-cd.md` §1). Gitleaks lui-même est sous licence MIT ; la clé n'est demandée que par l'action, et l'outil peut tourner seul (image `ghcr.io/gitleaks/gitleaks`, commande `gitleaks git`, code de sortie 1 si une fuite est trouvée). Une fois la licence passée, observé le 13/12/2026 : l'action télécharge gitleaks 8.24.3, puis échoue en 403 « Resource not accessible by integration » sur `GET /repos/{owner}/{repo}/pulls/8/commits`, avec l'en-tête `x-accepted-github-permissions: pull_requests=read`. Le jeton du workflow n'a que `contents: read`. Le code de l'action (`src/gitleaks.js`, tag `v2`) lit les commits de la PR pour choisir la plage à scanner, puis, si une fuite est trouvée et que `GITLEAKS_ENABLE_COMMENTS` ne vaut pas `false`, lit les commentaires de la PR et en écrit un (`createReviewComment`) ; un échec d'écriture n'est qu'un avertissement. Retenu : `pull-requests: read` sur le seul job `secrets`, et commentaires coupés (`.github/AGENTS.md` : « limiter les permissions »).
- **Dependency review** : observé sur la même PR, le job `dependency-review` échoue (« Dependency review is not supported on this repository. Please ensure that Dependency graph is enabled along with GitHub Advanced Security »). D'après la doc GitHub, la revue des dépendances, le code scanning et CodeQL sont gratuits pour un dépôt public, mais demandent le produit payant GitHub Code Security pour un dépôt privé. Le graphe des dépendances est activé sur le dépôt (capture des réglages, 13/12/2026). L'envoi du rapport SARIF de Trivy vers le code scanning (`upload-sarif`, job `dependencies`) relève de la même limite (DÉDUIT, non observé).
- **PR Dependabot** : les workflows qu'elles lancent ont un `GITHUB_TOKEN` en lecture seule par défaut et n'ont pas accès aux secrets Actions, seulement aux secrets Dependabot. La clé `permissions` peut élargir le jeton.

## Sources

- `git ls-remote --tags https://github.com/aquasecurity/trivy-action` et `git ls-remote` de chaque action citée dans `.github/workflows/` (13/12/2026).
- GitHub Advisory GHSA-69fq-xp46-6x23 / CVE-2026-33634, « Trivy ecosystem supply chain was briefly compromised » (24/03/2026) : « force-push 76 of 77 version tags in aquasecurity/trivy-action to credential-stealing malware » ; fenêtre « 2026-03-19 ~17:43 » à « 2026-03-20 ~05:40 » UTC ; « 0.35.0 is protected by GitHub's immutable releases feature ». Lu par un sous-agent.
- README de https://github.com/gitleaks/gitleaks-action : « GITLEAKS_LICENSE (required for organizations, not required for user accounts) ». Lu par un sous-agent ; la page `v2.md` n'a pas été lue.
- GitHub Docs, « Troubleshooting Dependabot on GitHub Actions » : « they receive a read-only GITHUB_TOKEN and do not have access to any secrets that are normally available ». Lu via Context7 (`/github/docs`).
- `gh api users/GoodFood-Alexis-Lukas-Gabriel` : `type` = `Organization`.
- Code de `gitleaks-action` au tag `v2` (`src/gitleaks.js`, lu avec `gh api`, 13/12/2026) : appels `GET …/pulls/{n}/commits`, `GET …/pulls/{n}/comments`, `pulls.createReviewComment` (dans un `try`/`catch` qui ne fait qu'un `core.warning`).
- Journaux des jobs `secrets` et `dependency-review` de la PR de GF-66, recopiés par Gabriel le 13/12/2026.
- README et LICENSE de https://github.com/gitleaks/gitleaks (licence MIT, images Docker, commandes, codes de sortie) ; lus via Context7 (`/gitleaks/gitleaks`).
- GitHub Docs, « About GitHub Advanced Security » (tableau de disponibilité : « Dependency review » non disponible pour un « Private repository without GitHub Code Security ») et « GitHub Advanced Security billing » (« All public repositories have access to code scanning, secret scanning, and dependency review ») ; lus via Context7.

## Limites

- Seuls les journaux de `secrets` et de `dependency-review` ont été lus ; les autres causes d'échec restent déduites.
- L'action demande les commits de la PR sans pagination : l'API en renvoie 30 par défaut, donc sur une PR de plus de 30 commits (par exemple `dev` → `main`), la plage scannée s'arrêterait au 30ᵉ (DÉDUIT du code, non observé).
- Les tags `v0.36.0` et `v0.28.0` n'ont pas été comparés aux commits que l'avis de sécurité dit légitimes.

## Pourra resservir pour

- GF-66 (pipeline GitHub Actions) et GF-75 (politique de sécurité : scans) ; les contrôles obligatoires `secrets` et `dependencies` des rulesets (`docs/ci-cd.md` §3).
- Le choix entre un tag et un SHA complet pour référencer une action (l'avis de sécurité conseille le SHA).
