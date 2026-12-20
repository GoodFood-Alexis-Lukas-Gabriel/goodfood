# Méthodes de fusion GitHub avec une branche `dev`

## Question

13/12/2026. La décision D-10 du livret Scrum fait passer les PR des stories par une branche `dev` de recette, puis une PR `dev` → `main`. Or `docs/ci-cd.md` (§3) et `.github/rulesets/main-branch-ruleset.json` imposent le squash seul et un historique linéaire sur `main`. Peut-on choisir la méthode de fusion branche par branche ? Que se passe-t-il si la PR `dev` → `main` est fusionnée en squash ?

## Réponse

- Dans un ruleset, la règle « Require a pull request before merging » peut imposer la méthode de fusion des branches qu'elle vise : `merge`, `squash` ou `rebase` (paramètre `allowed_merge_methods`, au moins une). On peut donc imposer le squash sur `dev` et le commit de fusion sur `main`.
- La méthode doit aussi être permise dans les réglages du dépôt (Settings → General → Pull Requests). Si le dépôt la désactive, la fusion est bloquée. Pour le cas ci-dessus, le dépôt doit permettre à la fois le squash et le commit de fusion.
- « Require linear history » interdit les commits de fusion sur la branche visée : seuls le squash et le rebase passent. Cette règle ne peut donc pas rester sur `main` si `dev` → `main` se fait par commit de fusion.
- Un squash de `dev` vers `main` crée un commit neuf sur `main`, et les commits de `dev` ne deviennent pas des ancêtres de `main`. À la PR suivante, GitHub compare depuis l'ancien point commun et remontre les changements déjà passés (DÉDUIT du fonctionnement du squash, pas essayé). Il faut alors refusionner `main` dans `dev` après chaque passage.

## Sources

- GitHub Docs, « Available rules for rulesets », sections « Require a pull request before merging » (« you can require a merge type of merge, squash, or rebase […] if the repository has disabled a merge method and the ruleset required a different method, the merge will be blocked ») et « Require linear history ». Lu via Context7 (`/github/docs`) le 13/12/2026.
- GitHub Docs, « About merge methods on GitHub » (« Merge methods set on the repository that conflict with the merge method rule will prevent merging »).
- Schéma REST « Get rules for a branch » : `parameters.allowed_merge_methods`, valeurs `merge`, `squash`, `rebase`.
- Dépôt : `docs/ci-cd.md` §3, `.github/rulesets/main-branch-ruleset.json`, `docs/pilotage-soutenance.md` §3. Branches distantes (`git ls-remote`, 13/12/2026) : `dev` existe, créée le 10/09/2026 sur le commit « feat: ajout de la base du projet », sans commit à elle ; `main` contient des commits de fusion (PR #6 et #7).

## Limites

- Les réglages réels du dépôt (rulesets actifs, méthodes permises) ne sont pas lus : `gh` n'était connecté qu'à un compte sans accès au dépôt (réponse 404). Les commits de fusion des PR #6 et #7 laissent penser que le ruleset de `main` n'est pas appliqué.
- Le comportement de la PR suivante après un squash `dev` → `main` n'a pas été essayé.

## Pourra resservir pour

- La décision D-10 du livret Scrum et le choix de la méthode de fusion `dev` → `main`.
- GF-26 (traçabilité Git ↔ Jira, protection de `main`, squash) et GF-75 (politique de sécurité : branches).
