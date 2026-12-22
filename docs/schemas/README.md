# Schémas de la soutenance

Trois schémas faits maison (ticket GF-96), à projeter à la soutenance et à insérer dans le support. Chacun a trois fichiers du même nom : le dessin (`.html`), son image (`.png`) et ce qu'il faut dire (`.md`), avec les questions probables du jury et les preuves.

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
    --screenshot="$PWD/$name.png" "file://$PWD/$name.html#image"
done
```

- Avec Chrome, remplacer `chromium-browser` par `google-chrome`.
- `#image` à la fin de l'adresse affiche le dessin seul, sans le texte de la page.
- Essayé le 22/12/2026 sous Linux avec Chromium 156, pas sous Windows ni macOS.
- Les dessins sont réglés pour la police Noto Sans. Sans elle, une autre police la remplace et un texte peut dépasser de son cadre.

## Mettre à jour un schéma

Quand un élément « prévu » a tourné pour la première fois :

1. Dans la page `.html`, retirer `planned` de la classe de son cadre, puis supprimer sa pastille (`planned-tag` et `planned-word`). La zone des pods, sur le schéma de Kubernetes, a la classe `planned-area` : la remplacer par `box`.
2. Pour une colonne entière de `tests-in-pipeline.html`, remplacer aussi `stage planned` par `stage done` dans son titre, et ajouter `on-stage` à la classe de ses textes.
3. Changer la date aux trois endroits de la page (en tête, dans la légende du dessin, sous la figure), puis dans le `.md`, avec le run qui le prouve.
4. Refaire l'image, puis la regarder : aucun texte coupé, aucune flèche sur un texte.

Le style commun (couleurs, police, traits) vit dans [schemas.css](schemas.css), que chaque page charge : le garder à côté d'elles, et refaire les trois images quand il change. Une page ne garde dans son `<style>` que ce qui lui est propre. Une couleur ne porte jamais seule une information : garder à côté le mot, le numéro ou le symbole.
