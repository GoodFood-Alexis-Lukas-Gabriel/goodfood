# CI/CD et revue — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../docs/ci-cd.md).

- Lire les workflows et scripts réels ainsi que la documentation CI/CD avant modification ; expliquer déclencheur, job et effet attendu.

- La détection des modules dépend des fichiers de build. Une matrice vide ou un job ignoré ne valide aucun composant.

- Préserver les contrôles `ci-gate`, secrets, dépendances et Quality Gate. Sonar ignoré faute de token ne signifie pas Quality Gate réussi.

- Les CODEOWNERS fictifs et les paramètres distants ne doivent pas être présentés comme configurés sans vérification.

- Ne pas affaiblir les checks pour faire passer une PR ; conserver les secrets dans les mécanismes prévus et limiter les permissions.

- La seconde solution CI/CD reste à décider. Faire comparer des exécutions et limites réelles ; distinguer scénario d’échec pédagogique et validation réelle d’un scanner.

- La revue IA complète la revue humaine demandée par la DoD. Ne pas inventer clé Jira, approbation ou preuve de run.
