# Hooks Git partagés

Hooks versionnés qui rattachent chaque commit à une story Jira
(cf. [docs/pilotage-soutenance.md §3](../docs/pilotage-soutenance.md#3-traçabilité-git-et-pull-requests)),
et qui vérifient le fichier de verrouillage des actions quand un workflow change.

| Hook | Rôle |
|---|---|
| `commit-msg` | **Bloque** un commit dont le message n'a pas de clé `GF-<n>`. |
| `prepare-commit-msg` | **Confort** : préfixe le message avec la clé lue dans le nom de branche si elle manque. |
| `check-actions-lockfile` | **Confort** : quand un workflow ou `actions.lock` est dans le commit, vérifie hors ligne que chaque action citée a une entrée dans `.github/workflows/actions.lock` (`gh actions-lock --verify-local`). Sans `gh` ou sans l'extension (`gh extension install github/gh-actions-lock`), il le dit et laisse passer. |

## Activation (une fois par clone)

Les hooks sont lancés par [prek](https://github.com/j178/prek), d'après
[`.pre-commit-config.yaml`](../.pre-commit-config.yaml) à la racine. prek lance aussi
gitleaks, qui bloque un secret dans les changements indexés.

1. Installer prek (voir la section *Installation* de sa page).
2. Si `core.hooksPath` a été réglé avant : `git config --unset core.hooksPath`.
3. Lancer :

```bash
prek install --allow-missing-config
```

`--allow-missing-config` laisse commiter sur une branche créée avant ce fichier.
Essayé avec Git 2.56 sous Linux et Git 2.39 sous macOS ; pas encore essayé sous Windows.
Dans un worktree, avec Git avant 2.54, ajouter `--scope repo` (hooks posés pour tous les worktrees).

Sous macOS/Linux, rendre les hooks exécutables si besoin : `chmod +x .githooks/*`.
Git Bash sous Windows les exécute sans changement de droits.

## Contournements

- Commits de merge / revert / fixup / squash : ignorés automatiquement.
- Ponctuel : `JIRA_SKIP=1 git commit -m "..."`.

Les vérifications équivalentes côté Pull Request sont le job CI `jira-key`
([.github/workflows/pr-lint.yml](../.github/workflows/pr-lint.yml)) pour la clé Jira,
et le job `actions-lockfile`
([.github/workflows/verify-actions-lockfile.yml](../.github/workflows/verify-actions-lockfile.yml))
pour le fichier de verrouillage, qui vérifie aussi en ligne d'où viennent ses entrées.
