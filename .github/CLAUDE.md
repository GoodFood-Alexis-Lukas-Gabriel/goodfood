# CI/CD et GitHub : instructions locales pour Claude Code

Complète le `CLAUDE.md` de la racine. Référence : `docs/ci-cd.md`.

- Avant de modifier un workflow ou un script, lire les fichiers réels et `docs/ci-cd.md`, puis dire le déclencheur, le job et l'effet attendu.
- La détection des modules dépend de leurs fichiers de build.
- Préserver les contrôles `ci-gate`, secrets, dépendances et Quality Gate. Un Sonar sauté faute de token ne veut pas dire que le Quality Gate est passé.
- Ne pas présenter un réglage distant (ruleset, CODEOWNERS, secrets du dépôt) comme actif sans l'avoir vérifié.
- Garder les secrets dans les mécanismes prévus et donner aux workflows le minimum de permissions.
- La seconde solution CI/CD est Jenkins (`docs/livret-scrum.md`, D-08). La comparaison s'appuie sur des exécutions réelles. Le scénario d'échec de `demo-failure.yml` sert à la démonstration : il ne remplace pas la validation réelle d'un scanner.
