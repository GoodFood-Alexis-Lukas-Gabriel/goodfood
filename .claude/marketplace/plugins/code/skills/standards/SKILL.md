---
name: standards
description: "Utiliser dès qu'un changement copie ou reprend des fichiers d'un module dans un autre (« tu copies ceux de… », « sur le même modèle que… », « reprends les mêmes fichiers », « copie-colle et change les noms »), crée un module alors que des modules du même genre existent, ou quand le même fichier existe dans deux modules ou plus. Aussi pour proposer ou relire la conception visée d'un changement ou d'un refactoring (nouvelles abstractions, helpers, interfaces, rangement en dossiers, renommages) quand elle grossit au-delà de la demande (over-engineering, nettoyages « tant qu'on y est »), ou pour contrôler le code écrit (noms, commentaires, comportement caché, cohérence avec le voisin). Tout langage, tout type de module. Pas pour : choisir un design pattern ou un bloc répété dans un seul fichier (code:patterns) ; reprendre un style ou des couleurs (ui:design) ; une sauvegarde ou une copie qui ne sert pas de base à du code (licence, configuration) ; une mise en commun dont le moyen est déjà ordonné."
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**), Bash(diff *), Bash(sha256sum *)
metadata:
  version: 0.5.2
  sources: "ECC (affaan-m/everything-claude-code) coding-standards (KISS/DRY/YAGNI, lisibilité). Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Garder le code au plus simple

## But
Chaque élément d'une conception proposée doit être demandé par la demande ou par un non négociable. Tout le reste est coupé ou remis à plus tard, avec ce qui le déclencherait.

**Principe :** le gagnant est la plus petite conception qui livre toute la demande, cohérente avec le projet, pas la plus élégante.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer).
**ENTRÉE :** les conventions du projet que tu lis dans le code, écrites comme fiches de pattern (règles communes). Sans projet, la partie « Sans projet » des règles communes.

## Échelle de suffisance (s'arrêter à la première marche qui tient)
1. **Faut-il que ça existe ?** La demande le dit, ou un non négociable l'exige. Sinon, le couper.
2. **Une convention ou un module existant du projet le couvre ?** Le réutiliser tel quel : mêmes noms, mêmes dossiers, même style.
3. **Le langage, la bibliothèque standard ou le framework le font déjà ?** Les utiliser.
4. **Une dépendance déjà installée le fait ?** L'utiliser. N'ajouter une nouvelle dépendance que pour plus de quelques lignes de travail.
5. **Seulement alors**, concevoir le minimum de code nouveau.

**Non négociables (jamais coupés) :**
- la validation des entrées aux frontières de confiance
- la gestion d'erreur qui évite une perte de données
- la sécurité
- l'accessibilité
- tout ce que la demande dit explicitement

## Contrôles de la conception (chaque « oui » change la conception)
Les contrôles généraux (une abstraction sans deuxième appelant, un helper pour deux appels, un renommage ou un nettoyage que la demande n'a pas demandé, un mécanisme voisin ignoré) sont des red flags des règles communes. Les contrôles ci-dessous sont propres à ce skill.

| Contrôle | Correction |
|---|---|
| Beaucoup de petites unités dont les interfaces pèsent plus que le contenu ? | Garder une seule unité plus profonde ; petit ne veut pas dire simple |
| Deux blocs proches fusionnés alors qu'ils portent des décisions différentes ? | Les garder séparés ; DRY parle du savoir, pas du texte |
| Une décision changée forcerait-elle des retouches à plus d'un endroit ? | Donner ce savoir à un seul propriétaire |
| Un refactoring sans test du comportement ? | Figer d'abord le comportement avec un test de non-régression (un test qui prouve que le comportement actuel ne change pas) |
| Une condition extraite ? | Vérifier son sens : l'original dit-il ce qui est valide ou ce qui est invalide ? Nommer l'extraction pareil |

## Un fichier copié d'un module à l'autre
Quand la demande copie des fichiers d'un module dans un autre, crée un module alors que d'autres du même genre existent, ou signale le même fichier dans plusieurs modules :
1. **Compter, fichier par fichier.** D'abord : un dossier commun existe-t-il déjà ? Alors l'utiliser, pas de nouvelle copie. Sinon : dans combien de modules ce fichier existe déjà (chercher aussi par contenu, des mêmes lignes sous un autre nom ; ignorer les dossiers installés ou générés), et en quoi les versions diffèrent (`diff`, `sha256sum`). Écrire **toujours** une ligne : `Compté : <fichier> dans N modules, écarts : … → piste dite` (2 versions) ou `→ proposé` (3 versions et plus) (ou `Sauté : … (signe observé)`).
2. **Deux niveaux, tous deux des pistes** (fixés par l'utilisateur) :
   - **2ᵉ version** (une seule version existe, la nouvelle copie serait la 2ᵉ) : copier, et **dire en une ligne** (une ou deux phrases courtes) que ce fichier existe déjà dans tel module et que le mettre en commun est possible. Une piste légère, valable pour la 2ᵉ version seulement : pas de question, pas de condition, la copie ne dépend pas de la réponse (« au plus simple d'abord »).
   - **3ᵉ version ou plus** (la copie demandée en ferait une 3ᵉ, ou il en existe déjà 3 ou plus), ou des versions qui ne sont plus pareilles par oubli (un correctif absent d'une copie compte ; un écart de nom ou de valeur propre au module ne compte pas) : le signal est **plus fort**, et pousse vers le refactoring. Le dire **avant de copier**, sans écrire aucun fichier du nouveau module tant que la proposition n'est pas faite : combien de versions, l'écart, la proposition de mise en commun. Cela reste une piste (étape 3), jamais une obligation. Au-delà de la 3ᵉ version, ne pas attendre que des fichiers soient identiques : chercher à regrouper un maximum de ce qui est commun (fichiers, blocs, valeurs), le plus simplement et le plus lisiblement possible pour un humain.
3. **Proposer, pas décider** (niveau 3ᵉ version et plus ; à 2 versions, la ligne de piste suffit, sans question ni liste d'options). Si un dossier commun existe déjà (étape 1), l'étape 1 l'emporte toujours : on l'utilise et on ne copie pas, même si l'utilisateur a dit « copie ». Sinon, à la 3ᵉ version et au-delà, la voie normale est la mise en commun (c'est l'option recommandée) : copier demande une vraie bonne raison, nommée dans la proposition (les besoins diffèrent, le module doit rester indépendant, l'utilisateur refuse la mise en commun). La demande de copier reste une demande de copier : elle est faite une fois la proposition posée et la réponse reçue (mise en commun choisie, ou « copier quand même »). Mettre en commun est une décision qui est à l'utilisateur (RF2) : elle est proposée, pas faite, même si la règle « pas de contenu hors demande » (RF3) compte la réutilisation dans la demande. La proposition se pose comme les autres choix de l'utilisateur (option recommandée en premier, chaque option avec son coût) : un dossier commun que chaque module va chercher, un fichier intermédiaire (une base commune que chaque module complète), un ensemble de valeurs partagé (couleurs, durées, constantes), une dépendance, ou garder les copies en le disant ; nommer au moins deux formes, dont une plus légère qu'un fichier commun entier quand elle suffit ; le coût (les modules deviennent liés : retoucher le fichier commun touche tous ceux qui s'en servent) ; ce qui diffère entre les versions (un paramètre, ou une variante séparée). Si l'utilisateur ne peut pas répondre : copier, puis écrire dans « Laissé de côté » : `fichier | N versions | mettre en commun | ce qui fait y revenir : sa décision`. S'il a déjà choisi le moyen, l'exécuter sans le re-proposer.
4. Des versions qui diffèrent parce que les besoins diffèrent restent séparées (« DRY parle du savoir, pas du texte »). À partir de 3 versions, la règle « pas de mécanisme plus lourd que le besoin » (RF4) ne s'y oppose pas (il y a plusieurs vrais utilisateurs) ; avec 2, la ligne de piste nomme ce qui est pareil (la raison de partager).

### Règle à poser dans le CLAUDE.md d'un projet de code
C'est l'unique version de ce texte : `project:intent` et les projets le reprennent d'ici, sans le réécrire sous une autre forme. À proposer tel quel (adapter les mots du projet), jamais à écrire sans l'accord de l'utilisateur :

> Quand un module reprend une partie d'un autre (un fichier, un bloc de code, une valeur) : dès la 2ᵉ version, dis-le en une ligne comme une piste (cette partie existe déjà dans tel fichier, la mettre en commun est possible), sans bloquer : copier reste permis. À partir de la 3ᵉ version de la même partie, ou si des versions ne sont plus pareilles par oubli (un correctif absent d'une copie), le signal est plus fort : propose avant de copier la mise en commun, avec le nombre de versions et l'écart mesuré (diff), pour pousser vers le refactoring ; ça reste une piste, jamais imposée ; copier à ce stade demande une vraie bonne raison (les besoins diffèrent, le module doit rester indépendant), sinon on factorise. Au-delà, cherche à regrouper un maximum de ce qui est commun, le plus simplement et le plus lisiblement possible pour un humain : un fichier commun, un fichier intermédiaire, un ensemble de valeurs partagé. Propose la forme ; ne la fais pas sans mon accord. Avant de copier, cherche s'il existe déjà un endroit commun dans le projet : s'il existe, utilise-le au lieu de copier.

Mauvais : copier pour un 3ᵉ module sans compter. Bon (3ᵉ version) : « Ce fichier existe déjà dans 2 modules, pareil à 4 lignes près ; on le met en commun avant d'en faire une 3ᵉ version, ou on copie et on regroupe plus tard ? » Bon (2ᵉ version) : « Je copie ce fichier du module A ; il existera alors en 2 versions, on pourra le mettre en commun si tu veux. »

## Niveau du code (les lignes que le changement écrit ou modifie)
Faire ce passage sur le code, après l'avoir écrit et avant de rendre compte. Sources : code-complexity (noms, commentaires, masquage de l'information), lean-code. La limite du boy-scout (le nettoyage « tant qu'on y est ») est un red flag (RF3, pas de contenu hors demande) ; la cohérence avec le code voisin se contrôle dans le tableau ci-dessous.

| Contrôle | Correction |
|---|---|
| Un nom qui a besoin d'un commentaire pour être compris, ou qui cache un comportement que l'appelant doit connaître (un lock, une transaction, un coût, un effet de bord) | Renommer pour que le nom dise ce qu'il fait et ce qu'il implique. Préférer le mot fonctionnel (à quoi il sert) ; n'ajouter le mot technique que quand il porte le comportement |
| Un appelé qui n'est correct que si l'appelant se souvient de quelque chose (prendre un lock d'abord, appeler X avant, vérifier Y) | Le mettre dans l'appelé, ou le rendre visible dans le nom et la signature |
| Deux mots pour une même idée dans le même code (get / fetch / find, remove / delete) | Le mot que le code autour utilise déjà |
| Un commentaire qui redit le code | Le supprimer ; garder les commentaires qui donnent la raison, un plafond ou une contrainte |

## Ce que le skill rend
1. **Conception :** le plus petit changement, en points. Chaque point nomme le besoin de la demande qu'il sert et la convention qu'il suit, avec la source citée et son niveau.
2. **Laissé de côté :** `élément | règle | remis à plus tard : plafond et ce qui ferait y revenir`.
3. **Même comportement** (refactorings seulement) : les entrées et sorties à figer, pièges de sens compris.
4. **Contrôles :** les contrôles de qualité existants du projet qui prouvent l'absence de régression (les citer). Vérifier que chacun tourne vraiment.
5. **Non vérifié :** les scores de complexité ou les mesures qu'aucun outil n'a produits sont `NON VÉRIFIÉ`, avec l'outil qui les mesurerait.
6. **Compté** (quand la section « Un fichier copié d'un module à l'autre » s'applique) : la ligne de comptage (qui dit « piste dite » ou « proposé » selon le niveau), et la proposition à partir de la 3ᵉ version (au moins deux formes de mise en commun, dont une plus légère qu'un fichier commun entier quand elle suffit).

Longueur : la règle de qualité des règles communes, sans compte de mots. La façon de committer, les règles de lint et les nettoyages à faire ensuite me reviennent.

## Limites

Les erreurs courantes sont les red flags des règles communes ; n'en citer un que s'il se déclenche. Les lignes ci-dessous sont les limites propres à ce skill.

| Limite franchie | Correction |
|---|---|
| Un regroupement qui oublie un élément | Vérifier que chaque élément déplacé arrive quelque part |
