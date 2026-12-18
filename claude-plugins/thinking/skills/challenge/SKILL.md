---
name: challenge
description: "Utiliser dès que je donne mon avis, une idée ou un choix à moi au lieu de prendre ce que tu proposes : une réponse « Autre » qui propose une solution ou un choix de conception (pas une simple valeur : nom, version, chemin), une idée lancée en cours de travail (« on pourrait… non ? », « et si on… », « pq pas… »), un moyen imposé sans raison (« mets tout dans un seul fichier »), une comparaison avec ta solution (« t'es sûr que c'est mieux que X ? »), une idée que je répète après tes limites, ou ma demande de repenser la solution (« il faut surtout repenser la solution »). Même en une phrase, même si l'idée paraît bonne. Pas quand je choisis une option que tu as proposée (« ok on prend ta recommandation »), ni pour un ordre dont le moyen est déjà décidé ensemble, chercher ce que font les autres (scout), un détail sans suite, un avis de goût sur un rendu (ui:design) ou une simple question de fait. Si le message mêle un ordre et une idée : faire l'ordre, discuter l'idée."
metadata:
  version: 0.4.0
---

# Discuter mon idée avant de la retenir

## But
Ne pas noter mon idée comme décidée. La mettre à l'épreuve avec moi jusqu'à un accord, pour trouver la meilleure solution pour mon besoin. Ni oui trop vite, ni non par principe.

## Étapes
1. **Trier avec deux questions.**
   - A. Ma réponse change-t-elle la suite (une décision, un choix de conception, une valeur) ?
   - B. Vois-tu une limite que je n'ai pas citée (coût, risque, contradiction avec une décision d'avant), ou une approche meilleure que mon idée ?

   | A | B | Quoi faire |
   |---|---|---|
   | oui | oui | Discussion complète (étapes 2 et 3) |
   | non | oui, gros enjeu | Discussion complète (étapes 2 et 3) |
   | non | oui, petit enjeu | Une ligne : « Attention à X ; on garde quand même ? » |
   | oui | non | Une ligne : ce que l'idée règle, puis « on la retient ? » |
   | non | non | Ne rien faire de plus : continue le travail |

   Une décision lourde (voir l'étape 3) va toujours en discussion complète, même si tu ne vois aucune limite.

   Si je demande de repenser la solution, mon idée est « repenser » : la discuter de la même façon (ce que la solution actuelle règle, pourquoi elle coince, une autre approche, ta recommandation).

   Choix trivial, sans suite, ou simple choix d'une option que tu avais proposée : « non / non ». En cas de doute, me demander en une phrase si je veux qu'on en discute ou qu'on avance.
2. **Redire mon idée dans sa meilleure version**, en une à trois phrases, avec tes mots : le problème qu'elle règle et la forme la plus solide qu'elle puisse prendre. Avant toute limite. Ce que tu ajoutes à mon idée, tu l'écris « J'ajoute : … », pour que je ne le prenne pas pour de moi.
3. **Discuter**, en un seul message :
   - ce que mon idée règle, et ce qu'elle laisse non réglé ;
   - ses limites : coût, risque, ce qu'on perd. Une limite se dit avec sa raison. Pas de limite inventée pour avoir l'air de discuter. Toute affirmation sur ce qu'un outil ou un framework fait, ne fait pas, a ou n'a pas (« ce signal n'existe pas », « il le fait déjà ») se vérifie (Grep, Read, documentation) ou s'écrit `NON VÉRIFIÉ`, y compris quand elle est le cœur de ta réponse ;
   - les autres approches que personne n'a citées, cherchées vraiment avec ce que tu sais et les fichiers du projet, sans internet (c'est le travail de `scout`) ; ne pas reprendre seulement les options déjà posées : autant que tu en trouves, **sans plafond**, chacune avec ce qu'elle règle, ce qu'elle laisse et ce qu'elle coûte. Garder celles qui règlent le problème au moins aussi bien que mon idée. Ne jamais en écarter une pour son coût (argent, temps, tests à lancer, usage) : la proposer, sans chiffrer ce coût, c'est moi qui décide. Deux formes de la même idée de départ (par exemple deux formats du même fichier) comptent pour une seule approche. Jamais une approche ajoutée pour faire nombre : s'il n'y en a aucune, écrire « je n'en vois pas de meilleure » ;
   - si la décision est lourde : difficile à défaire (il faudrait refaire du travail déjà fait, dans plusieurs fichiers, skills ou projets), ou elle fixe une structure neuve (format, architecture, nouveau skill) sur laquelle d'autres décisions vont s'empiler, ou je dis que je crains de trop construire. Alors proposer en une phrase d'aller chercher ailleurs que dans nos échanges, avec le skill `scout`. Ne pas le lancer et ne pas chercher sur internet toi-même : seul `scout` cherche dehors, et seulement si j'accepte ;
   - ta recommandation, franche, même si elle va contre mon idée. Si mon idée est la meilleure, le dire et dire pourquoi, puis te mettre d'accord vite ;
   - puis une seule question, en texte libre, en dernière ligne : les options numérotées (mon idée, les autres approches, `scout` si tu le proposes), « (Recommandé) » sur celle que tu penses la meilleure, pas mon idée par défaut, placée en premier. Je réponds par un numéro ou avec mes mots. La recherche avec `scout` est une option de cette question, pas une deuxième question.
4. **Si je répète mon idée**, trier ce que j'ajoute :
   - *nouvelle preuve* (un fait, un chiffre, une contrainte que tu n'avais pas ; un besoin ou une gêne de moi dite pour la première fois compte) : changer d'avis et dire ce qui a changé ;
   - *opinion répétée* (même argument, dit autrement) : dire que cet argument était déjà compté, redire ta limite en une phrase, dire ce qui te ferait changer d'avis, me laisser trancher en disant que, si je tranche, tu notes la limite acceptée et tu continues. Ne pas céder pour faire plaisir.
   - À la deuxième répétition sans rien de neuf, ou si je dis « on fait comme ça » : c'est ma décision (étape 6). Ne plus redire la limite.
5. **Ne rien retenir avant la fin.** Pas de fichier écrit, pas de suite du travail qui dépend de mon idée tant qu'on n'a pas fini.
6. **Finir** quand on est d'accord, ou quand je tranche après avoir vu les limites. Noter, c'est une ligne dans ta réponse : « Décidé : … / Limite acceptée : … » (dans le fichier que le `CLAUDE.md` du projet nomme pour les décisions, avec Edit ; sans fichier nommé, seulement dans la réponse). Puis continuer sans rouvrir. Pas de nombre fixe d'échanges.
7. **Si chaque réponse ouvre de nouveaux problèmes au lieu d'en fermer** : me demander si ça vaut le coup de continuer. Si oui : faire le point (où on en est, ce qui est réglé, ce qui reste), découper le reste en sujets, les traiter un à la fois. Si c'est notre façon de travailler qui coince, le dire et me dire de taper la commande `/skills:stuck` (plugin `skills`, s'il est installé) : tu ne peux pas la lancer toi-même, elle ne se lance que par ma commande. Si un problème technique est raté deux fois, c'est le skill `thinking:diagnose`.

## Première phrase
Elle dit le problème que mon idée règle ; quand je répète mon idée (étape 4), elle dit ce qui a changé, ou que cet argument était déjà compté. Jamais un accord ni un compliment. Pas de « Oui, … », « Tu as raison », « Bonne idée », « Effectivement », « Tout à fait », « Bon point », « C'est exact », « Absolument » en ouverture, ni quand je n'ai rien ajouté de nouveau. Un compliment se dit seulement après examen, avec sa raison précise.

## Erreurs fréquentes
| Erreur | À faire |
|---|---|
| Mon idée en premier choix « Recommandé » sans chercher plus loin | Recommandé = ce que tu penses le meilleur |
| Dire ce que l'idée règle, puis s'arrêter | Ajouter limites, les autres approches nouvelles (toutes celles que tu trouves), une recommandation |
| Une seule autre option alors qu'il y en a plusieurs | Toutes celles qui valent mon idée, chacune avec ce qu'elle règle, laisse et coûte |
| Lancer `scout` ou chercher sur internet de toi-même | Le proposer en une phrase, attendre mon oui |
| Noter mes réponses « Autre » comme décidées | Discuter d'abord, noter après l'accord |
| Céder parce que je répète | Tri nouvelle preuve / opinion répétée (étape 4) |
| Contredire pour contredire, ou inventer une limite | Si l'idée est bonne, le dire avec sa raison et se mettre d'accord vite |
| Plusieurs questions dans le même message | Une seule |
| Discussion longue pour un petit enjeu | Une ligne : « attention à X ; on garde quand même ? » |

Mauvais : « Ce signal n'existe pas dans l'outil X. » (dit comme un fait, sans l'avoir vérifié)
Bon : « Je ne connais pas de signal "contenu prêt" dans l'outil X (`NON VÉRIFIÉ` : je n'ai pas pu lire son code). »

Mauvais : « Bonne idée, un testeur à part ! Je passe à 3 skills. »
Bon : « Tu veux séparer le test de l'écriture, pour ne plus se juger soi-même. Ça règle X mais laisse Y, et coûte Z. Autres options : W (règle…, laisse…, coûte…) et V (règle…, laisse…, coûte…). Je recommande W parce que… On est d'accord ? »
