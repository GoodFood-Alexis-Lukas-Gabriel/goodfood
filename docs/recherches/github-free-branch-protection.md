# Protéger une branche avec l'offre GitHub Free (dépôt privé d'une organisation)

## Question

Date : 2026-12-20. Ce que GitHub permet sur `goodfood`, dépôt privé de l'organisation `GoodFood-Alexis-Lukas-Gabriel`, pour garder une branche : ruleset, protection de branche, contrôles requis, approbation par les propriétaires du code (`CODEOWNERS`). Question posée en préparant la fusion de #12 (GF-26), dont la doc dit que le contrôle `jira-key` est « requis dans le ruleset `main` » et que `CODEOWNERS` « impose l'approbation d'un autre développeur ».

## Réponse

- L'organisation est sur l'offre `free`.
- Les rulesets sont réservés aux offres GitHub Team et Enterprise. Sur ce dépôt, la création d'un ruleset et d'une protection de branche a été refusée (403) le 19/12.
- Sans ruleset ni protection de branche, aucun contrôle n'est requis : un contrôle rouge (`jira-key`, `ci-gate`…) se voit sur la PR mais n'empêche pas la fusion (déduit : les contrôles requis sont une règle de ruleset ou de protection de branche).
- `CODEOWNERS` désigne des relecteurs. Rendre leur approbation obligatoire passe par des revues requises, donc par une protection de branche ou un ruleset : pas possible ici.

## Sources

- [About rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets) (lu le 20/12) : les rulesets sont proposés « for customers on GitHub Team and GitHub Enterprise plans ».
- [About code owners](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/about-code-owners) (lu le 20/12) : les propriétaires sont demandés en relecture quand une PR touche leurs fichiers, sauf sur une PR en brouillon ; leur approbation n'est obligatoire que si un administrateur a activé les revues requises.
- API GitHub, 20/12 : `gh api orgs/GoodFood-Alexis-Lukas-Gabriel --jq .plan.name` renvoie `free`.
- Essai du 19/12 : création d'un ruleset et d'une protection de branche sur ce dépôt, refusée (403).

## Limites

- La page sur les propriétaires du code, lue le 20/12, ne dit pas si les demandes de relecture automatiques marchent sur un dépôt privé avec l'offre Free : non vérifié. Les PR #9, #12 et #14 n'en ont reçu aucune, mais cela ne tranche pas : #9 et #14 ne touchent que `docs/`, sans propriétaire dans le `CODEOWNERS` de `dev`, et le propriétaire de `.github/` (touché par #12) est une équipe `@goodfood/…`, d'une organisation qui n'est pas la nôtre.
- Les offres et la doc de GitHub changent : relire les pages avant de s'appuyer sur cette note.

## Pourra resservir pour

- GF-26 (#12) : les garde-fous décrits dans `docs/pilotage-soutenance.md` et le commentaire de `.github/CODEOWNERS`.
- `docs/ci-cd.md` §3, qui dit que la règle de `main` impose une PR et au moins une revue (ticket à créer).
- Un choix d'offre GitHub, si l'équipe veut des contrôles qui bloquent la fusion.
