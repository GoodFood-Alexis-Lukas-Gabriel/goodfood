---
name: tests
description: Utiliser pour écrire, compléter, ranger ou relire les tests d'un changement - où vivent les tests et dans combien de fichiers, comment nommer un test, ce que prouve un test, mocks ou vraie base ou vrai moteur, quels cas limites couvrir - ou quand un contrôle qui échoue donne envie de modifier un test existant.
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**)
metadata:
  version: 0.1.1
  sources: "Clean Code ch. 9 (une idée par test, noms, F.I.R.S.T., limites). Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Écrire les tests d'un changement

## But
Ranger, écrire et juger les tests d'un changement pour qu'ils se lisent comme la spécification de la fonctionnalité.

**Principe :** les tests d'une fonctionnalité restent ensemble ; un test prouve un comportement, et ne dit que ce qu'il prouve.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer). N'y citer un red flag que s'il se déclenche.
**ENTRÉE :** les conventions de test du projet que tu lis dans le code (framework, dossiers, noms, langue des noms affichés). Regarder d'abord trois tests existants et les suivre ; ne demander que si le projet n'en a aucun.

## Rangement
1. **Un fichier de test par fonctionnalité.** Il contient les cas de la fonctionnalité, cas limites compris. Si un fichier existe pour elle, le compléter.
2. **Petit reste petit.** Deux tests courts, ou environ 100 lignes : un seul fichier, sans cérémonie.
3. **Découper par partie logique** quand au moins deux de ces signes sont là (valeurs provisoires, à affiner avec l'expérience) :
   - le fichier dépasse 300 lignes ;
   - il contient plus de 15 tests ;
   - ses tests mockent plus de 4 collaborateurs différents ;
   - ses tests ont besoin de commentaires de section pour être regroupés.

   Mettre alors les fichiers dans un dossier au nom de la fonctionnalité, un fichier par partie logique, nommé d'après le comportement qu'il couvre.
4. **Pas un fichier par classe par réflexe.** Une règle qui s'applique dans plusieurs classes se teste avec la fonctionnalité, un cas par endroit où elle doit tenir.

## Un test
- **Une idée par test**, nommée d'après le comportement (`should_<attendu>_when_<condition>`, ou la forme du projet). Plusieurs assertions vont bien quand elles vérifient une seule idée.
- **Build, operate, check.** Mêmes entrées avec des valeurs différentes : un seul test paramétré.
- **Indépendant et rejouable :** pas d'ordre entre les tests, pas de vraie horloge, de réseau ni d'état partagé.

## Ce qu'il faut couvrir
- chaque chemin d'erreur que le changement ajoute ;
- les limites : vide, un, `n-1`, `n`, `n+1` ;
- un bug : le test de non-régression, qui échoue avant la correction ;
- un refactoring : des tests qui figent le comportement actuel, écrits d'abord.

## Mock ou vrai moteur
- Logique et enchaînement : un test unitaire avec des mocks.
- Un comportement qui dépend de la façon dont le moteur marche (une requête, un lock, une migration, un mapping d'ORM, une valeur par défaut du framework) : un mock ne fait que répéter ce que tu as supposé. Utiliser le moyen du projet qui teste avec une vraie base, ou étiqueter l'affirmation `NON VÉRIFIÉ`. Ne jamais la dire vérifiée parce qu'un mock était d'accord.

## Tests existants
- Adapter la préparation d'un test à un changement de comportement décidé est permis ; le dire, avec la raison.
- Affaiblir une assertion, sauter ou supprimer un test, ou retirer une partie de la fonctionnalité pour ne pas toucher un test ne l'est pas (RF9) : s'arrêter et me demander.

## Ce que le skill rend
1. **Où :** le fichier ou le dossier, et pourquoi (compléter, nouveau, découper).
2. **Cas :** chacun relié à l'effet ou à la règle qu'il prouve.
3. **Pas testable en unitaire :** ce qui demande le vrai moteur, et comment on le vérifie à la place.
