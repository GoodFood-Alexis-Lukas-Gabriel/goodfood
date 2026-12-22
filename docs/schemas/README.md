# Schémas de la soutenance

Trois schémas faits maison (ticket GF-96), à projeter à la soutenance et à insérer dans le support. Les trois dessins sont dans une seule page, [schemas.html](schemas.html), à ouvrir dans un navigateur. Chacun a aussi deux fichiers du même nom : son image (`.png`) et ses notes (`.md`), avec ce qu'il faut dire, les questions probables du jury et les preuves.

| Schéma | Son message | Critère noté |
|---|---|---|
| [Cycle de vie DevSecOps](devsecops-lifecycle.md) | La sécurité est dans chaque phase, et la boucle recommence | Le cycle de vie et ses phases, en DevSecOps (2 points). Aide aussi pour les métiers et leurs interactions (1 point) |
| [Intérieur de Kubernetes](kubernetes-components.md) | On écrit l'état voulu, Kubernetes y ramène la réalité tout seul | L'architecture interne de l'environnement managé (2 points) |
| [Place des tests dans la CI/CD](tests-in-pipeline.md) | Les tests les plus rapides arrêtent la fusion, les plus complets arrêtent la livraison | Les types de tests, bien placés dans le pipeline (2 points) |

Les textes exacts sont dans la grille et les consignes : [docs/consigne/](../consigne/).

## Lire un schéma

La légende est la même sur les trois :

- **flèche bleue** : le chemin normal ;
- **trait rouge** : ce qui arrête, ou une panne ;
- **bouclier vert** : un contrôle de sécurité ;
- **pointillés et mot « prévu »** : décidé, mais pas encore exécuté chez nous. Un trait plein a déjà tourné au moins une fois, même dans une pull request pas encore fusionnée.

## Mettre une image dans le support

L'image est au format 16:9 (3840 × 2160) : elle prend toute une diapositive, et son titre est déjà dedans. Reprendre comme texte alternatif celui de l'image en tête du `.md`.

## Refaire une image

Depuis la racine du dépôt, avec Chromium ou Chrome :

```bash
cd docs/schemas
for name in devsecops-lifecycle kubernetes-components tests-in-pipeline; do
  chromium-browser --headless=new --user-data-dir="$(mktemp -d)" --hide-scrollbars \
    --window-size=1920,1080 --force-device-scale-factor=2 \
    --screenshot="$PWD/$name.png" "file://$PWD/schemas.html#${name}-image"
done
```

- Avec Chrome, remplacer `chromium-browser` par `google-chrome`.
- La fin de l'adresse, par exemple `#tests-in-pipeline-image`, affiche ce dessin seul, sans le reste de la page.
- Essayé le 22/12/2026 sous Linux avec Chromium 156, pas sous Windows ni macOS.
- Les dessins sont réglés pour la police Noto Sans. Sans elle, une autre police la remplace et un texte peut dépasser de son cadre.

## Mettre à jour un schéma

Quand un élément « prévu » a tourné pour la première fois :

1. Dans `schemas.html`, retirer `planned` de la classe de son cadre, puis supprimer sa pastille (`planned-tag` et `planned-word`). La zone des pods, sur le schéma de Kubernetes, a la classe `planned-area` : la remplacer par `box`.
2. Pour une colonne entière du schéma des tests, remplacer aussi `stage planned` par `stage done` dans son titre, et ajouter `on-stage` à la classe de ses textes.
3. La date vaut pour les trois schémas : vérifier que les deux autres disent encore vrai, puis la changer aux deux endroits de la page (en tête et dans la légende) et dans les trois `.md`. Ajouter dans les notes du schéma changé le run qui le prouve.
4. Refaire les trois images, puis les regarder : aucun texte coupé, aucune flèche sur un texte.

La légende, les pointes de flèche, le bouclier et la silhouette sont écrits une seule fois, en tête de `schemas.html` ; un nouveau schéma les reprend avec `<use href="#legend"/>`. Les couleurs, la police et les traits vivent dans [schemas.css](schemas.css), à garder à côté de la page. Une couleur ne porte jamais seule une information : garder à côté le mot, le numéro ou le symbole.
