# Hooks Git locaux dans le monorepo : pre-commit, prek, lefthook

## Question

13/12/2026. Avant le push, on veut vérifier deux choses sur le poste : le message de commit (clé `GF-<n>`) et l'absence de secret. Plus tard, on veut aussi lancer le formateur ou le linter de chaque service. Le dépôt est un monorepo découpé par service (Java, C#, React, React Native). Deux questions en découlent : une config à la racine, ou une par service ? Un outil pour tous, ou un par langage ?

## Réponse

- **Git n'a qu'un dossier de hooks par dépôt.** Il exécute un seul script par événement (`pre-commit`, `commit-msg`…), dans `.git/hooks` ou dans le dossier réglé par `core.hooksPath` (`git help githooks`). Deux outils qui installent chacun leur script se remplacent. Il faut donc un seul gestionnaire de hooks pour tout le dépôt, qui lance ensuite les outils de chaque langage.
- **Seuls les fichiers du commit sont vérifiés.** Par défaut, pre-commit ne passe à un hook que les fichiers indexés (sans `--all-files`). Le filtre `files:` du hook réduit encore la liste. Le hook gitleaks lance `gitleaks git --pre-commit --staged` et ne lit donc que les changements indexés. Un secret déjà présent ailleurs dans le dépôt ne bloque pas le commit des autres.
- **pre-commit** : Python obligatoire. Un seul `.pre-commit-config.yaml` à la racine, avec un filtre `files:` par hook. Pas de config par sous-dossier. Il installe lui-même les environnements Python, Node, Go et Rust ; .NET demande l'outil sur le poste. Il refuse de s'installer quand `core.hooksPath` est réglé.
- **prek** : il lit le même `.pre-commit-config.yaml`, en binaire seul, sans Python. Son « workspace mode » accepte un fichier de config par sous-dossier :
  - chaque sous-projet ne reçoit que les fichiers de son dossier et y lance ses hooks ;
  - un fichier vu par un sous-projet passe aussi aux configs des dossiers parents, sauf `orphan: true` ;
  - on peut lancer un seul service : `prek run services/order-service/`.

  Il respecte un `core.hooksPath` local. Il est encore en version 0.x.
- **lefthook** : binaire seul, un seul `lefthook.yml`, avec `root:` et `glob:` par commande. Il n'installe aucun langage : les outils doivent être sur le poste. Il refuse de s'installer quand `core.hooksPath` est réglé, sauf avec `--force` ou `--reset-hooks-path`. Son format n'est pas celui de pre-commit.

| Critère | pre-commit | prek | lefthook |
|---|---|---|---|
| Prérequis | Python | aucun (binaire) | aucun (binaire) |
| Config par service | non | oui (workspace mode) | non (`root` et `glob` dans un seul fichier) |
| Installe l'environnement du hook | oui (Python, Node, Go, Rust) | oui (Python, Node, Go, Rust, Ruby, Bun, Deno ; .NET expérimental) | non |
| `commit-msg`, `prepare-commit-msg` | oui | oui | oui |
| `core.hooksPath` réglé | refuse | respecte le réglage local | refuse (sauf `--force`) |
| En CI | `pre-commit run --all-files` | `j178/prek-action` | `lefthook run pre-commit --all-files` |
| Version, licence (13/12/2026) | 4.7.0, MIT | 0.6.1, MIT | 2.3.2, MIT |

## Essai du 13/12/2026 (prek 0.6.1, Git 2.56, Linux, clone jetable de la branche `doc` d'Alexis)

- **Où prek s'installe :** avec Git 2.54 ou plus, `prek install` enregistre ses hooks dans la config Git locale (`hook.prek-managed-<type>.event` et `.command`), sans écrire de fichier. Les scripts de `.githooks/` restent intacts. Git lance d'abord les hooks de sa config, puis le script du dossier de hooks (`git help hook` : « hookdir is run last »). Avant Git 2.54, prek écrit des fichiers dans le dossier de hooks (doc de prek, `cookbook.md`).
- **Config essayée :** les deux scripts d'Alexis en hooks `repo: local` (`language: script`, étapes `prepare-commit-msg` et `commit-msg`), plus le hook `gitleaks` v8.30.1. Sans `core.hooksPath`, un seul `prek install` suffit.
- **Résultats :**
  - Le message « ajout endpoint » sur `feature/GF-302-order-api` devient « GF-302: ajout endpoint ». `GF-302` est le numéro d'avant Jira de l'API Commande, aujourd'hui GF-38.
  - Le même message sur une branche sans clé est refusé.
  - Une fausse clé Stripe ajoutée au commit est refusée (`stripe-access-token`). Si elle n'est pas dans le commit, celui-ci passe.
  - Un `.pre-commit-config.yaml` dans `services/order-service/` ne tourne que si le commit touche ce dossier, dans ce dossier et avec des chemins relatifs. Le gitleaks de la racine voit aussi les fichiers du service. `prek run --all-files services/order-service/` lance ce seul service.
- **Pièges vus :**
  - Sans `default_stages: [pre-commit]`, gitleaks tourne aussi aux étapes du message de commit.
  - Sur une branche créée avant l'arrivée de la config, le commit est bloqué. `prek install --allow-missing-config` saute prek dans ce cas.
  - Le premier commit télécharge Go et compile gitleaks : 740 Mo dans `~/.cache/prek`, durée non mesurée. Le hook `gitleaks-system` éviterait ça, mais chacun devrait installer gitleaks lui-même.

## Sources

- `git help githooks` : un seul dossier de hooks, `$GIT_DIR/hooks` ou `core.hooksPath`.
- pre-commit : https://pre-commit.com/ ; Context7 `/pre-commit/pre-commit` (`run` ne travaille que sur les fichiers indexés sans `--all-files`, `filenames_for_hook` applique `files`/`exclude`, `install` refuse avec `core.hooksPath`). L'action `pre-commit/action` est en maintenance seule.
- gitleaks : https://raw.githubusercontent.com/gitleaks/gitleaks/master/.pre-commit-hooks.yaml (hooks `gitleaks`, `gitleaks-docker`, `gitleaks-system`).
- prek : https://github.com/j178/prek, `docs/reference/workspace.md`, `docs/monorepos.md`, `docs/faq.md` (`core.hooksPath`), `docs/diff.md`.
- lefthook : https://github.com/evilmartians/lefthook, `docs/configuration/root.md`, `glob.md`, `run.md`, `docs/usage/commands/install.md`.
- Versions et licences : `gh api` le 13/12/2026.

## Limites

- Essayé seulement sous Linux, avec Git 2.56. Rien n'a été essayé sous Git Bash Windows ni avec un Git antérieur à 2.54.
- Rien ne dit que pre-commit ou prek installent Java : un hook Java devra utiliser le JDK du poste.
- Avant Git 2.54, si `core.hooksPath` pointe vers `.githooks/`, prek y écrirait ses fichiers et pourrait remplacer les scripts d'Alexis. C'est déduit de l'aide de `prek install`, pas essayé. Sans `core.hooksPath`, il écrit dans `.git/hooks`.
- On n'a pas vérifié si prek passe à un hook `prepare-commit-msg` le deuxième argument de Git (la source du message), que le script d'Alexis lit. Le commit de fusion essayé est quand même resté correct.
- prek est en 0.x : son format et ses options peuvent encore changer.

## Pourra resservir pour

- Le choix de l'outil de hooks (décision 5 de la refonte de la config IA, 13/12/2026).
- Le ticket GF-26 (relier Jira et Git), le critère « cycle DevSecOps » de la grille, et la comparaison des deux CI/CD.
