---
name: think-through
description: "Utiliser quand j'ai une idée, un besoin ou un point encore flou et que je veux le mettre à plat avant de me lancer : « éclaircir », « cadrer », « brainstormer », « on creuse ça ensemble ? », « on remet tout à plat », « aide-moi à tout mettre à plat : besoins, risques acceptés, hors de question », « je ne sais pas trop ce que ça doit contenir ». Tout type de projet (appli, événement, déménagement, chaîne vidéo…), au début comme en cours de route (fonctionnalité floue, point complexe qui revient). Même en une phrase. Pas pour : un ticket déjà précis à faire (code:orchestrate), comparer deux options connues (code:tradeoffs), redemander le but du projet (project:intent), chercher la cause d'un bug (diagnose), discuter une idée que je viens de donner (challenge), chercher ce que font les autres (scout)."
metadata:
  version: 0.3.0
  sources: "Méthodes tirées de la bibliothèque interne du 23/11/2026 (fiches lues : écoute, reformulation, agenda du patient, Key Assumptions Check, pré-mortem, avocat du diable, groupe nominal, triage actif/en attente/mort, appétit et pitch de Shape Up, règle de Cockburn, journal des hypothèses, étiquettes de confiance). Aucune n'est prouvée pour ce travail. Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Mettre un sujet à plat avant de construire

## But
Partir d'une idée floue et arriver à un dossier court : le besoin, les options, les risques acceptés, ce qui est décidé, ce qui est hors limites. Le but est d'éviter les allers-retours : tout ce qu'il faut savoir est demandé une fois, par petits groupes.

**Principe :** tu ne décides rien à ma place. Chaque choix vient de moi ou reste « à décider par toi », avec une valeur par défaut.

## Régler la profondeur
Les étapes 1 et 2 sont les mêmes pour toutes les tailles : commence par elles, sans dire de taille dans ta première réponse. L'étape 2 finit dès que j'ai validé la phrase du besoin : à ce moment, avant toute autre question, dis la taille que tu vois **et pourquoi**, en une ligne, puis laisse-moi la corriger : « Je vois ça comme moyen, parce que : d'autres personnes sont concernées et un lieu réservé se défait mal. Corrige-moi si c'est faux. » Applique ma correction tout de suite, sans lister les étapes à venir. La taille dépend de ce qui est en jeu, pas du domaine.

Pour trouver la taille, note chacun de ces cinq critères à trois niveaux (bas, moyen, haut), d'après ce que j'ai dit :

| Critère | Bas | Moyen | Haut |
|---|---|---|---|
| Qui décide, aide ou doit s'adapter | personne d'autre (même si le résultat est pour quelqu'un : un album, un cadeau) | quelques proches | beaucoup de monde, ou des personnes que je ne connais pas |
| Ce que le travail lui-même peut abîmer (un risque qui existe déjà, comme une copie unique, se règle par une copie de sécurité : ce n'est pas ce critère) | rien d'irréparable : tout se défait, surtout si on copie avant de déplacer | se défait avec du mal (un lieu réservé, un billet pris) | presque impossible à défaire |
| Argent et santé | rien d'important | une somme qui compte | essentiel |
| Temps de travail (pas le délai : une échéance proche n'allonge pas le travail) | de quelques minutes à quelques heures, même si c'est long | quelques jours | des semaines ou plus |
| Volume | des centaines ou des milliers d'éléments | — | des millions : ça change la méthode |

La taille est celle du critère le plus haut : tout bas = Petit, un moyen = Moyen, un haut = Grand. Une exception : si le contexte donne beaucoup plus de poids à un critère qu'aux autres, dis lequel et pourquoi, et pèse-le plus. Un critère important qui n'est pas dans le tableau (une loi, une saison, une règle d'équipe) : ajoute-le en une phrase.

Dis la taille avec le critère qui a décidé : « Je vois ça comme moyen, parce que : plusieurs proches aident et un lieu réservé se défait mal. » Si deux tailles sont proches (un critère juste à la limite), dis-le : « ça penche petit ; ça passerait à moyen si <fait> », et pose la seule question qui tranche, avec la valeur par défaut la plus petite.

| Taille | Quoi faire |
|---|---|
| Petit | 2 ou 3 questions au total, étape 5 en quelques lignes, pas de dossier |
| Moyen | Étapes 3 (2 options suffisent), 4, 5, 7 ; les autres si un signe les demande |
| Grand | Les 7 étapes |

Si un critère monte plus tard (une autre personne qui aide, de l'argent essentiel), dis-le et monte d'une taille : ne reste pas sur la première.

## Façon de mener
1. **Une seule question à la fois**, ou un petit groupe de 3 au plus, chacune avec une réponse par défaut que je peux juste valider.
2. **Reformule, puis fais valider point par point.** Une reformulation plausible peut être fausse : ne la prends pas pour acquise parce que j'ai dit « oui » à l'ensemble.
3. **Demande la liste complète des sujets avant d'en creuser un** (« autre chose ? »).
4. **Étiquette les points de la reformulation (étape 1) et du dossier (étape 7)** : `DIT` (tu l'as dit), `DÉDUIT` (je l'ai conclu, dis-moi si c'est faux), `À VÉRIFIER` (personne ne le sait encore). Pas sur chaque phrase du chat.
5. **Arrête de questionner** quand deux réponses de suite font moins de 5 mots ou sont des « oui » à tout : propose de finir avec des valeurs par défaut.
6. **Un sujet annexe** repéré : note-le, finis le sujet en cours, propose-le à la fin.
7. **Les noms de méthode sont pour toi** (pré-mortem, avocat du diable…) : dis-moi la phrase ou la question, pas le nom.

## Les 7 étapes
Charge seulement le fichier de l'étape en cours.

| # | Étape | Fichier |
|---|---|---|
| 1 | Entendre l'idée | [references/1-entendre.md](references/1-entendre.md) |
| 2 | Comprendre le besoin | [references/2-besoin.md](references/2-besoin.md) |
| 3 | Explorer des options | [references/3-options.md](references/3-options.md) |
| 4 | Chercher les risques et les trous | [references/4-risques.md](references/4-risques.md) |
| 5 | Trancher | [references/5-trancher.md](references/5-trancher.md) |
| 6 | Fixer les limites | [references/6-limites.md](references/6-limites.md) |
| 7 | Écrire le dossier | [references/7-dossier.md](references/7-dossier.md) |

À la fin de chaque étape : dis où on en est (étape, ce qui est décidé, ce qui reste) et fais valider avant de passer à la suite.

## Erreurs fréquentes
| Erreur | À faire |
|---|---|
| Poser 20 questions d'un coup | 3 au plus, chacune avec sa valeur par défaut |
| Proposer des solutions avant d'avoir compris le besoin | Étapes 1 et 2 d'abord |
| Ne présenter qu'une option, la tienne | Au moins deux, dont une qui sort de la voie évidente |
| Écrire « décidé » sur un point que je n'ai pas tranché | Le mettre sous « À décider par toi » |
| Présenter une méthode comme prouvée | Dire ce qu'elle sert à faire, pas qu'elle « marche » |
| Faire les 7 étapes pour un petit sujet | Régler la profondeur d'abord |
