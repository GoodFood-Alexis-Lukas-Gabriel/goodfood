# Hooks Git partagés

Hooks versionnés qui rattachent chaque commit à une story Jira
(cf. [docs/pilotage-soutenance.md §3](../docs/pilotage-soutenance.md#3-traçabilité-git-et-pull-requests)).

| Hook | Rôle |
|---|---|
| `commit-msg` | **Bloque** un commit dont le message n'a pas de clé `GF-<n>`. |
| `prepare-commit-msg` | **Confort** : préfixe le message avec la clé lue dans le nom de branche si elle manque. |

## Activation (une fois par clone)

```bash
git config core.hooksPath .githooks
```

Sous macOS/Linux, rendre les hooks exécutables si besoin : `chmod +x .githooks/*`.
Git Bash sous Windows les exécute sans changement de droits.

## Contournements

- Commits de merge / revert / fixup / squash : ignorés automatiquement.
- Ponctuel : `JIRA_SKIP=1 git commit -m "..."`.

La vérification équivalente côté Pull Request est le job CI `jira-key`
([.github/workflows/pr-lint.yml](../.github/workflows/pr-lint.yml)).
