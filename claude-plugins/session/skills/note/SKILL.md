---
name: note
description: "Utiliser quand je veux garder de quoi reprendre le travail dans une autre conversation : une note de reprise (ou « passation ») avant un /clear, « fais la note avant que je clear », « de quoi repartir de zéro sans perdre le fil », « j'arrête là, note où on en est », « mets ça de côté pour demain », contexte devenu trop gros. Aussi quand un rappel automatique est là, que la tâche est finie et qu'une décision en attente ou une étape suivante doit rester après le /clear. Même sans les mots « note » ni « clear ». Pas pour un résumé dans le chat, une question ou un ordre sur /clear ou /compact, un CHANGELOG, un README, un document pour une autre personne, une note dans un fichier que je nomme, ni une leçon (learning:capture)."
metadata:
  version: 0.1.2
  sources: "Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Note de reprise

## But
Écrire un petit fichier qui permet de reprendre le travail après un `/clear`, dans une autre conversation, sans relire celle-ci. Plusieurs conversations peuvent tourner en même temps dans un projet : la note d'une conversation n'écrase jamais celle d'une autre.

## Quand
Voir la description. Si l'utilisateur demande la note, fais-la, même si la tâche n'est pas finie. Si seul un rappel automatique en parle, que la tâche continue et que la suite a besoin du contexte actuel : pas de note.

## Étapes
1. **Choisir le fichier.** Regarde avec Glob ce qu'il y a dans `.claude/reprises/`, à la racine du projet (là où est le dossier `.claude/`, pas un sous-dossier : le dossier de travail a pu changer avec un `cd`).
   - Tu as déjà écrit une note dans cette conversation : réécris-la au même chemin.
   - Sinon, nouveau fichier `<aaaa-mm-jj>-<sujet>.md` : sujet de 2 à 5 mots, en minuscules, avec des tirets, sans accent. Un fichier de ce nom que tu n'as pas écrit ici est la note d'une autre conversation : change le sujet, ne l'ouvre pas.
2. **Écrire depuis la conversation.** Ne relis un fichier que pour avoir un chemin exact.
3. **Contrôler « Décidé »** : pour chaque ligne, retrouve la phrase de l'utilisateur ; sinon passe-la dans « Reste ».
4. **Écrire la note avec Write, en un seul appel**, avec le modèle ci-dessous (6 000 caractères au plus ; si ça dépasse, raccourcis « Fait » d'abord). Ne modifie aucun autre fichier.
5. **Dire en deux lignes** le chemin de la note, et que l'utilisateur peut faire `/clear` puis écrire « Reprends à <chemin> ».

## Modèle
```
# Note de reprise : <projet> : <sujet> (<jj/mm/aaaa>)
Statut : à reprendre

But : <la demande de départ, en une phrase, avec les mots de l'utilisateur>

## Fait
<seulement ce que la suite touche, avec le chemin du fichier ou de la preuve ; le reste en une ligne>

## Décidé (par l'utilisateur)
<chaque décision qu'il a dite, avec ses mots si possible>

## En cours
<ce qui était ouvert à l'arrêt : fichier, commande, où on en est>

## Reste (dans l'ordre)
<les étapes ; une idée proposée sans décision s'écrit ici : « À décider : … »>

## À relire (5 fichiers au plus)
<chemin, avec les lignes si possible ; rien d'autre n'est à relire>

## Ne pas refaire
<ce qui a été essayé et a échoué, avec la raison en une ligne>

## Pièges
<ce qui a coûté du temps ou surpris : par exemple un fichier généré qu'il ne faut pas modifier>
```
Une rubrique sans contenu s'écrit « rien » : la forme reste la même d'une note à l'autre.

## Règles qui s'oublient
- **« Décidé » ne contient que ce que l'utilisateur a dit.** Un « oui » à une explication, « on verra » ou « plus tard » ne sont pas une décision.
  - Mauvais : « Décidé : passer à PostgreSQL » (tu l'as proposé, il a répondu « peut-être »).
  - Bon : « Reste : À décider : passer à PostgreSQL (proposé ; réponse : « peut-être »). »
- **« À relire » est une liste complète : rien d'autre n'est à relire.** Un numéro de ligne seulement s'il vient d'une lecture récente ; sinon le nom de la fonction.
  - Mauvais : « À relire : tout le dossier `src/` ».
  - Bon : « À relire : `src/api/client.py`, fonction `fetch_all` ».
- **Ne recopie pas** ce qui est déjà dans un `CLAUDE.md` ou un plan : donne le chemin.
- **L'essai raté va dans « Ne pas refaire »**, avec la raison : sinon la prochaine conversation le refait.
- **Aucun mot de passe, clé ou jeton** dans la note, même vu dans un journal.

## Erreurs fréquentes
| Erreur | À faire |
|---|---|
| Écrire sur la note d'une autre conversation | Un nom de fichier nouveau |
| Faire deux notes pour la même conversation | Réécrire la première au même chemin |
| Mettre une idée non décidée dans « Décidé » | « Reste », en « À décider » |
| Résumer toute la séance | Seulement de quoi reprendre : rubriques du modèle |
| Écrire la note dans un sous-dossier du projet | La racine du projet |
