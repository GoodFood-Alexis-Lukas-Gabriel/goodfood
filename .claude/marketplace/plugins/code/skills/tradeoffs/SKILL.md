---
name: tradeoffs
description: Utiliser quand une demande admet plus d'une conception crédible, pour choisir entre réutiliser un pattern existant du projet et en introduire un nouveau, quand une recommandation doit être argumentée avant de coder - au niveau d'une fonctionnalité, d'un module, d'une application ou d'un système distribué - ou quand une discussion de conception glisse vers un pattern de structure plus lourd (layers, modules, ports and adapters, événements, CQRS, sagas, microservices).
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/tradeoffs/references/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/patterns/references/**)
metadata:
  version: 0.1.1
  sources: "ECC (affaan-m/everything-claude-code) agents/architect.md (Trade-Off Analysis, Red Flags) ; levnikolaevich/claude-code-skills ln-23-system-design-proposal-builder. Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Peser les options

## But
Comparer seulement les options qui pourraient vraiment être choisies, les juger toutes sur les mêmes critères, et en recommander une. La décision me revient.

**Principe :** un pattern est un candidat, pas un but.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer, option 0).
**GRILLE :** `${CLAUDE_PLUGIN_ROOT}/skills/tradeoffs/references/architecture-grid.md` (portée, coût, retour arrière et prérequis de chaque pattern de structure ; chaînes problème → pattern). La lire dès qu'une option dépasse la fonctionnalité ou nomme un pattern de structure.
**ENTRÉE :** ce que tu lis dans le code (les habitudes du projet, écrites comme fiches de pattern) et les lignes de grille consultées. C'est la base des preuves. Sans projet, la partie « Sans projet » des règles communes. Quand une option est un pattern local (Strategy, Decorator, state machine…), prendre sa portée, son coût, son retour arrière et son piège dans le catalogue du skill `patterns` (`${CLAUDE_PLUGIN_ROOT}/skills/patterns/references/catalog.md`) ; elle est admise par la même règle que toute autre option.

## Admettre une option
- L'**option 0**, telle que les règles communes la définissent, vient en premier.
- Admettre une autre option seulement quand les **deux** conditions tiennent :
  - elle respecte les contraintes de la demande ;
  - un développeur de ce projet pourrait raisonnablement la choisir.
- Une option que la demande ou le code écarte n'est pas listée.
- Quand une seule option est crédible, dire pourquoi, en condensé, et s'arrêter là.

## Monter en portée
Partir de la structure actuelle du projet (niveau projet) et prendre l'option de plus petite portée qui répond au besoin : fonctionnalité, puis module, puis application, puis distribué.
- Monter d'un niveau demande une raison nommée, venue de la demande ou du code (volume, déploiement séparé, atomicité entre services, besoin d'historique ou de rejeu, latence). Sans raison, rester au niveau du dessous. Suivre une chaîne problème → pattern de la grille un cran à la fois, et seulement quand ce problème est là.
- Nommer le mécanisme par sa vraie forme à sa portée. Un scheduled job qui écrit des lignes de synthèse est un scheduled job avec des données calculées ; CQRS, event sourcing et saga sont gardés pour leurs formes complètes.
- Une fiche tirée d'une ligne de grille porte sa portée, son coût et son retour arrière : s'en servir dans les critères ci-dessous au lieu de les estimer.

## Critères (les mêmes pour chaque option)
| Critère | Ce qu'on écrit |
|---|---|
| Adéquation | Les besoins de la demande qu'elle couvre ou qu'elle manque |
| Cohérence | Le précédent qu'elle suit et celui dont elle s'écarte (noms, forme des routes, layering), chacun avec sa source citée et son niveau (par exemple une habitude vue 4 fois dans le projet, niveau projet, avec ses citations) |
| Portée et rayon d'impact | fonctionnalité · module · application · distribué, et ce qui doit changer ailleurs |
| Retour arrière | Ce qu'une annulation touche. Des données en base et des contrats publics le rendent difficile |
| Coût | Nouveaux concepts, dépendances, tables, endpoints, infrastructure |
| Risques | Ce qui peut échouer, et ce qui est `NON VÉRIFIÉ` |

**Règle des conventions :** quelle habitude sert de tie-break entre deux options, les règles communes le disent (le poids d'une source). Un nouveau pattern doit nommer la contrainte de la demande que la convention ne peut pas tenir. Réutiliser une convention qui ne colle pas est un Golden Hammer ; en rejeter une sans cette contrainte est du Not-Invented-Here.

## Ce que le skill rend
1. **Décision à prendre :** en condensé, avec le niveau de portée.
2. **Options :** chacune en condensé, avec sa provenance (pattern, source citée, niveau). Puis un seul tableau de comparaison : une ligne par option, une colonne par critère.
3. **Recommandation :** `Recommandé : option N`, avec les raisons rattachées aux critères, en condensé. Puis `Statut : proposé, la décision te revient`. Puis `Changerait si :` suivi de l'hypothèse ou du seuil qui la ferait basculer et, sous la portée distribuée, `Monter si :` la raison qui justifierait le niveau de portée suivant.
4. **À décider par toi :** chaque choix pas tranché ici, avec une valeur par défaut proposée.
5. **Remis à plus tard :** les mécanismes volontairement pas proposés maintenant, chacun avec ce qui ferait y revenir.

Longueur : la règle de qualité des règles communes, sans compte de mots. Les classes à créer, les tests et les étapes viennent après le choix, pas dans cette comparaison.

## Relire son brouillon
Relire le brouillon avec les red flags des règles communes, surtout RF4 (optimisation prématurée, couplage fort) et RF5 (Golden Hammer, Not-Invented-Here, analysis paralysis). N'en citer un que s'il se déclenche.
