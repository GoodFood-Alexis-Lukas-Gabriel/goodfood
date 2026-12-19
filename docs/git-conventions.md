# Conventions Git de GoodFood

Ce document fixe les noms de branches, les messages de commit et les titres de
Pull Request. Il s'appuie sur la spécification
[Conventional Commits 1.0.0](https://www.conventionalcommits.org/en/v1.0.0/),
avec la clé Jira `GF-<n>` en plus.

Ailleurs :

- les tâches de traçabilité (lier Jira et Git, revue, CI) :
  [pilotage-soutenance.md](pilotage-soutenance.md) §3 ;
- la protection des branches et la fusion en squash côté GitHub :
  [ci-cd.md](ci-cd.md) ;
- la liaison GitHub et Jira : [connexion-git-jira.md](connexion-git-jira.md).

## 1. Types

Le type dit la nature du travail. Il sert pour la branche comme pour le commit.

| Type | Pour | Exemple |
|---|---|---|
| `feat` | Un comportement nouveau : un endpoint, un écran, une étape de la Saga, un message | l'endpoint `POST /orders` |
| `fix` | La correction d'un défaut | une position GPS plus ancienne écrase la dernière |
| `docs` | La documentation seule : `docs/`, un `README.md` | la stratégie de tests |
| `chore` | L'outillage, sans changement de comportement : CI, Helm, hooks, dépendances, configuration, rangement | le workflow Sonar |
| `test` | Les tests seuls, sans changer le code testé | le test de charge de la commande |

Un changement qui mélange plusieurs natures prend le type de son but principal :
un `feat` livré avec ses tests reste un `feat`.

## 2. Branches

Forme : `<type>/GF-<n>-<sujet-court-en-anglais>`, créée depuis `dev`.

```text
feat/GF-23-order-create
fix/GF-41-delivery-position
docs/GF-73-test-strategy
chore/GF-74-sonar-setup
```

- Une branche par ticket Jira, courte : elle vit le temps d'une Story ou d'une
  tâche.
- Le type de la branche dit le sujet global. Ses commits peuvent avoir des
  types différents (un `fix` dans une branche `feat`).
- Les branches ouvertes par Dependabot (`dependabot/…`) gardent leur nom.
- Les branches créées avant ce document (`feature/…`) gardent leur nom : on ne
  renomme pas une branche déjà poussée.

## 3. Messages de commit

Forme de la première ligne :

```text
<type>(<zone>): <description en français> (GF-<n>)
```

- **Zone** : la partie du dépôt touchée, d'après l'[organisation du
  dépôt](architecture-technique.md#7-organisation-du-repository). Pour un
  service, son dossier sans `-service` (`order`, `catalog`, `payment`,
  `delivery`, `notification`) ; sinon `saga`, `web`, `mobile`, `gateway`,
  `apis`, `infra`, `tests`, `ci`. La zone peut manquer quand le changement
  touche tout le dépôt : `chore: mettre à jour les hooks (GF-26)`.
- **Description** : en français, à l'infinitif, sans point final. Elle dit ce
  que le commit fait, pas comment.
- **Clé Jira** : à la fin de la première ligne, entre parenthèses. Elle relie le
  commit au ticket dans Jira. Pas de *smart commits* (`#comment`, `#time`) :
  voir [connexion-git-jira.md](connexion-git-jira.md) §3.
- **Corps** (facultatif) : après une ligne vide, le pourquoi du changement.
- **Pieds** (facultatifs) : après une ligne vide, par exemple
  `Co-Authored-By: …`.

### Changement incompatible

Un changement qui casse un contrat de `apis/` (un endpoint REST ou un message
de la Saga) prend un `!` avant les deux-points, et le contrat change de
version (`eventVersion` pour un message, voir
[architecture-technique.md](architecture-technique.md) §4) :

```text
feat(order)!: renommer orderId en order_id dans OrderCreated (GF-23)
```

### Exemples

Les clés des exemples de ce document sont fictives : prendre celle du ticket
réel.

```text
feat(order): créer l'endpoint de commande (GF-23)
fix(delivery): ignorer une position GPS plus ancienne que la dernière (GF-41)
docs: écrire la stratégie de tests (GF-73)
chore(ci): analyser chaque module avec Sonar (GF-74)
test(saga): rejouer une étape sans réponse (GF-36)
```

### Contrôles

- Le hook `commit-msg` refuse un commit sans clé `GF-<n>` sur sa première ligne.
- Le hook `prepare-commit-msg` ajoute la clé lue dans le nom de la branche quand
  elle manque.
- Les commits de fusion, de `revert`, `fixup!` et `squash!` ne sont pas
  contrôlés. Pour passer le contrôle une fois : `JIRA_SKIP=1 git commit …`.

Les hooks s'installent une fois par clone avec prek : voir
`.githooks/README.md`.

## 4. Pull Requests

- Une PR par branche, vers `dev`, avec le modèle
  `.github/pull_request_template.md`.
- **Titre** : la même forme qu'un message de commit, par exemple
  `feat(order): créer l'endpoint de commande (GF-23)`. La fusion en squash vers
  `dev` fait de ce titre le message du commit gardé : c'est lui qui reste dans
  l'historique, pas les commits de la branche.
- Le contrôle de PR `jira-key` refuse une PR sans clé `GF-<n>` dans le nom de la
  branche ni dans le titre.
- `dev` passe dans `main` à la Sprint Review, par un commit de fusion, pour
  garder sur `main` les commits des Stories et leurs auteurs (décision D-10 du
  [livret Scrum](livret-scrum.md)).

## 5. Versions et tags

Aucune règle de numéro de version n'est décidée pour le POC. Le workflow
`cd.yml` se lance aussi sur un tag `v*`.
