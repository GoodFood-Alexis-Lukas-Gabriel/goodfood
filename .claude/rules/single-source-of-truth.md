# Chemins, noms et valeurs communes

Obligation. Le but : qu'un changement qui peut arriver (un dossier qui bouge, un nom qui change, une valeur qui évolue) touche le moins d'endroits possible.

- **Principes sur lesquels on s'appuie** : une source unique de vérité (une valeur, un chemin ou un nom est défini à un seul endroit), DRY (un même savoir n'est pas écrit à deux endroits), et éviter la « chirurgie en rafale » (_shotgun surgery_ : un changement qui oblige à modifier beaucoup de fichiers).
- **En pratique** : ailleurs que dans sa définition, on lit la variable, la fonction ou le fichier commun qui donne la valeur (par exemple le contrat dans `apis/`, les values Helm dans `infra/helm/`, `.github/scripts/detect-modules.sh` pour la liste des modules), on ne la recopie pas.
- **Un chemin ou une valeur écrits en dur à plusieurs endroits sont une dette**, qu'on provoque en le sachant. Quand on ne peut pas faire autrement (un outil qui n'accepte pas de variable à cet endroit), le dire en une ligne dans le compte rendu, avec la raison, et, si elle reste, la noter dans la section « Dettes et limites acceptées » de `docs/livret-scrum.md` (une dette ne devient pas un ticket Jira). Ne pas la laisser passer sans qu'on l'ait dite.
