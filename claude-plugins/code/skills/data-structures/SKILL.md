---
name: data-structures
description: Utiliser quand le code d'une demande doit regrouper, trier, classer (top-N), dédoublonner, faire un lookup, découper en fenêtres ou parcourir des données en mémoire, pour choisir entre faire ce travail dans la requête ou dans le code de l'application, ou quand le choix d'une collection (list, map, set, tree, heap, queue, graph, cache) est mis en question pour le volume, la mémoire ou la complexité.
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/data-structures/references/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/data-model/references/**)
metadata:
  version: 0.1.1
  sources: "CP-Algorithms (structures de données) ; Data-Oriented Design (Fabian) ; patterns d'optimisation de Game Programming Patterns ; moteurs de stockage de DDIA. Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Choisir une structure de données

## But
Choisir la structure en mémoire d'après les opérations qui dominent, leur fréquence, la quantité de données qu'elles touchent et la mémoire disponible. Préférer la structure native la plus simple, et laisser le travail là où il tourne déjà bien.

**Principe :** une structure ne change que quand une opération nommée, à un volume donné, ne peut pas être servie par la structure actuelle.

**GRILLE :** `${CLAUDE_PLUGIN_ROOT}/skills/data-structures/references/grid.md` (complexités, quand l'utiliser et pas quand, opération courante → premier choix).
**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer, étiquettes). Sans projet, sa partie « Sans projet ».

Ce qui est rangé en base (tables, colonnes, index) relève du skill `data-model` ; les volumes et l'effet sur les performances, du skill `impact`.

## Étapes
1. **Profil.** Lister les opérations principales (regrouper, trier, top-N, lookup, test d'appartenance, plage, fenêtre, parcours), leur fréquence (par requête, par passage d'une tâche) et `n` avec sa preuve (données de test, demande, configuration), ou `INCONNU`. Quand `n` est `INCONNU`, ajouter un ordre de grandeur marqué `NON VÉRIFIÉ`, avec la façon de le mesurer, et la limite de mémoire qu'il implique. Un chiffre calculé depuis des données de test ou de la configuration cite ce dont il est calculé et porte `CALCULÉ`.
2. **Option 0.** Où le travail se fait-il aujourd'hui : dans la requête en base ou dans le code de l'application ? Quelle structure garde ces données aujourd'hui (une citation) ? C'est l'option 0.
3. **Grille.** Prendre dans la grille le premier choix de chaque opération. Passer à une structure plus riche seulement quand le profil nomme l'opération et le volume qui la demandent.
4. **Juste avant rapide.** Quand la demande porte sur un résultat faux, la correction est dans la logique (clé de tri, tie-break, ordre de l'agrégation). La structure ne change pas.

## Ce que le skill rend (dans cet ordre, sauter les sections vides)
1. **Profil des opérations :** `opération | fréquence | n (preuve ou INCONNU) | limite de mémoire`.
2. **Choix :** `opération → structure ou algorithme | se fait dans (requête / mémoire) | temps, mémoire | suit (une citation, ou une ligne de la grille) | niveau`. `Aucune nouvelle structure` est une ligne valable.
3. **Alternatives :** chacune en condensé, avec le volume ou l'opération à partir duquel elle gagnerait.
4. **À décider par toi :** les choix de sens que la structure ne tranche pas (clé de tri, tie-break, timeout, plafond), chacun avec ta valeur par défaut.
5. **Passé à `data-model`** (chacun en condensé) : tout ce qui doit être rangé en base. Nommé ici, pas conçu.
6. **Pas vérifié :** un comportement du moteur de base ou de l'ORM (plans de requête, syntaxe acceptée) est `NON VÉRIFIÉ` ; un comportement à l'exécution déduit de la lecture est `DÉDUIT`, avec le code dont il est déduit.

Longueur : la règle de qualité des règles communes, sans compte de mots. Les données de test, le code et les remarques à côté sont laissés de côté ; les classes à créer viennent après le choix, pas dans ce compte rendu.

## Repères rapides
| Situation | Par défaut |
|---|---|
| Les données viennent d'une base, et l'opération est un filtre, un tri, une limite ou un regroupement | Le laisser dans la requête ; en mémoire seulement si la requête ne sait pas l'écrire |
| Top-N, n ≤ 10³ en mémoire | Trier et garder N |
| Top-N sur un grand n ou un flux | Un heap de taille N : O(n log N) |
| Regrouper puis ordonner dans chaque groupe | Map clé → liste, chaque liste triée une fois |
| n inconnu | La structure la plus simple ; écrire `n INCONNU` |

## Limites

Les erreurs générales sont les red flags des règles communes ; n'en citer un que s'il se déclenche. Les lignes ci-dessous sont les limites propres à ce skill.

| Limite franchie | Correction |
|---|---|
| Tables, colonnes et clés d'unicité conçues ici, ou le choix de stockage existant rejeté | Garder le stockage du projet comme base ; une ligne condensée sous « Passé à `data-model` » |
