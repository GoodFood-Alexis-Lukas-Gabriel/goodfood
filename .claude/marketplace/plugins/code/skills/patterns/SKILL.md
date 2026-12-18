---
name: patterns
description: Utiliser quand un changement dans une fonctionnalité ou un module pose la question d'un design pattern - Strategy, Factory, State, Decorator, Adapter, Observer, Command, Chain of Responsibility, pipeline, repository local, composition over inheritance - quand des branches répétées, des switch sur un type, des blocs copiés-collés ou des wrappers enchaînés appellent une abstraction, ou quand un refactoring doit rester cohérent avec la façon dont le code le fait déjà.
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/patterns/references/**)
metadata:
  version: 0.1.1
  sources: "GoF (23 patterns) rangés comme Refactoring.Guru ; Patterns.dev (formes JavaScript) ; Game Programming Patterns (découplage, comportement porté par les données) ; Fowler PoEAA (Repository, Special Case, Value Object, Separated Interface) ; EIP et Azure pipes and filters. Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Choisir un pattern local

## But
Décider si un pattern local mérite sa place, le nommer par la forme qu'il prend vraiment, et dire ce qu'il coûte, comment le défaire et où il casse d'habitude.

**Principe :** la façon dont le projet gère déjà la même variation est l'option 0 ; un pattern du catalogue demande un signe dans le code et une deuxième variante qui existe déjà.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer). Les erreurs courantes sont ses red flags ; n'en citer un que s'il se déclenche.
**CATALOGUE :** lire `${CLAUDE_PLUGIN_ROOT}/skills/patterns/references/catalog.md` (signe, pas quand, portée, coût, retour arrière, forme native et piège courant de chaque pattern).
**ENTRÉE :** ce que tu lis dans le code. Sans projet, la partie « Sans projet » des règles communes.
**S'APPLIQUE AUSSI :** l'échelle de suffisance de `standards`, à tout ce que ce skill propose. Plus large qu'un module, c'est une décision de structure, traitée par `tradeoffs` (« Monter en portée »).

## Décider (s'arrêter à la première étape qui tranche)
1. **Précédent du projet.** Comment le projet gère-t-il déjà ce genre de variation (wrappers, lookups, enums, switch) ? Citer chaque endroit et donner le nombre. C'est l'option 0.
2. **Signe.** Le signe de la ligne du catalogue tient-il dans le code ou la demande, maintenant ? Sinon : `Pattern : aucun` et la construction simple (méthode privée, condition, boucle). Dans un refactoring, la construction simple est le code existant déplacé sans changement dans l'unité extraite ; le réécrire dans une autre construction (`switch`, stream, map) va dans « Laissé de côté », sauf si le but de la demande ne peut pas être atteint sans.
3. **Deuxième variante.** Strategy, Factory, State, Bridge et Abstract Factory demandent 2 variantes ou plus qui existent aujourd'hui. Les compter. Le compte est nécessaire, pas suffisant : un aiguillage qui reste un `switch` ou une condition dans une seule méthode est une construction simple, donc le verdict est `Pattern : aucun`, quel que soit le nombre de cas. Un verdict de pattern demande une structure où les variantes se branchent (interface, map de fonctions ou table de wrappers) et un appelant qui s'en sert.
4. **Forme native.** Nommer la forme native (fonction, map, `switch` sur un enum, composant wrapper, intercepteur du framework) et garder le nom du pattern entre crochets, comme la ligne du catalogue consultée.
5. **Piège.** Lire le piège courant de la ligne et les tests « Avant de nommer un pattern » du catalogue : l'ordre pour Decorator, Chain of Responsibility et Pipeline ; le sens pour les conditions extraites.

## Ce que le skill rend (dans cet ordre, sans les sections vides)
1. **Verdict :** `Pattern : aucun, <construction simple>` ou `Pattern : <forme native> [ligne du catalogue]`, puis la portée (fonctionnalité ou module) et la raison, en condensé (signe + nombre de variantes).
2. **Conception :** `élément | forme | suit (citation et nombre, ou ligne du catalogue) | niveau | coût | retour arrière`.
3. **Contrôle du piège :** le piège de chaque ligne utilisée, et comment la conception l'évite. Pour une chaîne qui dépend de l'ordre, écrire l'ordre actuel, de l'extérieur vers l'intérieur, et l'ordre que donne la nouvelle construction. Pour une condition extraite, son sens.
4. **Autres options** (crédibles seulement) : chacune en condensé, avec pourquoi elle perd ici.
5. **Laissé de côté :** les améliorations que la demande n'a pas demandées (constantes remontées, réécriture du traitement des exceptions, constructions plus récentes du langage, renommages, découpage de fichiers) : `élément | pourquoi pas maintenant | ce qui ferait y revenir`.
6. **À décider par toi :** chaque choix, avec une valeur par défaut proposée (tests d'abord, emplacement des fichiers, noms).
7. **Non vérifié :** un comportement de bibliothèque ou de framework pas vérifié dans la version installée, et une mesure qu'aucun outil n'a produite, sont `NON VÉRIFIÉ`, chacun avec la façon de le vérifier.

Longueur : la règle de qualité des règles communes, sans compte de mots. Les signatures, les plans de types et les arborescences de fichiers viennent après le choix, pas ici ; pas de nombres de lignes.

## Repères rapides
| Signe | Première réponse |
|---|---|
| Long method, conditions imbriquées | `Pattern : aucun`, extraire des méthodes privées |
| `switch` ou condition sur un type, dans une seule méthode | `Pattern : aucun`, garder ou extraire le `switch` |
| Le même aiguillage sur un type répété à 2 endroits ou plus, ou des variantes ajoutées de l'extérieur | Map de fonctions ou interface [Strategy / Factory Method] |
| La même stack de wrappers répétée pour chaque entrée | Table des entrées + une fonction qui applique les wrappers existants [Decorator] ; contrôle de l'ordre |
| Un statut vérifié à plusieurs endroits | Enum + table de transitions [State machine] |
| Des types externes qui fuient dans le code métier | Fonction de mapping à la frontière [Adapter] |
| Une classe de base qui a grossi pour une seule sous-classe | Délégation [Composition over inheritance] |
