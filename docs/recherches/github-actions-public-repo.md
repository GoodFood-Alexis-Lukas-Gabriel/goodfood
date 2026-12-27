# Minutes GitHub Actions et dépôt public

## Question

Date : 2026-12-25. Rendre public le dépôt `goodfood` lèverait-il le blocage de la CI ? Le 24/12, GitHub a cessé de lancer les jobs de l'organisation (annotation : « recent account payments have failed or your spending limit needs to be increased ») ; les minutes reviennent vers le 01/01/2027, une semaine avant la soutenance.

## Réponse

- Sur un dépôt public, les runners standard hébergés par GitHub (`ubuntu-latest`…) sont gratuits et ne consomment pas le crédit inclus de l'offre. Toute notre CI tourne sur ces runners : elle ne coûterait plus rien.
- Restent payants sur un dépôt public : les « larger runners » (nous n'en utilisons pas). La doc ne dit pas si le stockage des artefacts et du cache l'est.
- Ce que la doc ne dit pas : si un job d'un dépôt public part quand le compte est bloqué pour un paiement échoué ou une limite de dépense. Elle dit seulement que l'usage est bloqué « once you consume the included compute usage », et que l'usage public n'entre pas dans ce compte. Vu le 25/12 : les jobs sont repartis une fois le dépôt public (voir Limites).
- Sur l'offre Free, le crédit inclus d'une organisation pour les dépôts privés est exprimé en dollars (12 $ par mois, soit environ 2 000 minutes Linux 2 cœurs à 0,006 $), et il revient au début de chaque cycle de facturation.
- Autres effets d'un dépôt public (notes voisines) : les rulesets de `dev` et `main` s'appliqueraient sur l'offre Free ([github-free-branch-protection.md](github-free-branch-protection.md)) ; SonarCloud passerait à l'offre gratuite pour l'open source ([code-quality-gate.md](code-quality-gate.md)) ; les journaux des runs seraient gardés 90 jours au plus ([github-actions-log-retention.md](github-actions-log-retention.md)).

## Sources

- [GitHub Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions), lu le 25/12/2026 :
  - « The use of standard GitHub-hosted runners is free: In public repositories; For GitHub Pages; For Dependabot. » ;
  - « Standard GitHub-hosted runners in public repositories » : usage qui « remains free independently and does not reduce the included compute usage » ;
  - « Larger runners are billed for public repositories. » ;
  - tableau des offres : « GitHub Free for organizations | 500 MB | $12 USD | 10 GB » (artefacts, crédit mensuel, cache par dépôt) ; « The included compute usage resets at the start of each billing cycle. » ;
  - « If your account does not have a valid payment method on file, usage is blocked once you consume the included compute usage. »
- Annotation des jobs bloqués du 24/12/2026 (citée plus haut).

## Limites

- Observé le 25/12/2026 : le dépôt est public depuis la PR #79 de Gabriel (`gh repo view` : `PUBLIC`), et les workflows CI, CD et Security de `dev` sont repartis (runs lancés à 15:05 UTC, en cours). Le compte était encore bloqué la veille : un dépôt public échappe donc bien au blocage, au moins dans ce cas.
- La date de mise à jour de la page n'était pas visible. Les offres de GitHub changent : relire la page avant de s'appuyer sur cette note.
- Rendre le dépôt public publie tout l'historique Git, branches et PR comprises. Ce qui a été lu ou copié pendant qu'il était public le reste, même si on le repasse en privé ([github-organization-member-rights.md](github-organization-member-rights.md)).
- Effet sur les images de GHCR non vérifié : la visibilité d'un paquet se règle à part de celle du dépôt ([ghcr-private-images.md](ghcr-private-images.md)).

## Pourra resservir pour

- Le blocage de la CI de fin décembre 2026, et la fusion des PR en attente avant la soutenance.
- La protection de `dev` et `main` (`docs/consignes-et-decisions.md`) : écrite le 20/12/2026 pour un dépôt privé, revue avec la PR #79 (GF-26) quand le dépôt est devenu public.
