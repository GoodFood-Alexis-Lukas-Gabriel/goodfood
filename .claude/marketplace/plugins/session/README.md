# session

Écrire une note de reprise avant un `/clear`, pour reprendre le travail dans une autre conversation sans relire l'ancienne.

## En clair : ce qu'il t'apporte

**État** : en service.

**Pour qui, et quand.**
- Tous ceux qui travaillent longtemps sur un même sujet : une étude sur plusieurs jours, un cahier des charges, une analyse.
- Ceux qui passent d'un poste à l'autre, ou qui mènent plusieurs sujets en parallèle.

**Ce qu'il apporte.**
- Une **note de reprise** courte, écrite avant de vider la séance, toujours dans le même ordre : le but, ce qui est fait, ce qui est décidé, ce qui est en cours, ce qui reste, les pièges.
- Dans la note, la partie « Décidé » ne contient que ce que tu as dit toi-même. Une idée de Claude sans réponse claire reste « à décider ».
- Aucun mot de passe ni aucune clé dans les notes.

**Ce qu'on peut en attendre.** Une reprise en une phrase (« Reprends à <la note> ») au lieu de relire l'ancienne conversation. Le gain de coût n'est pas mesuré.

**Exemple, fonctionnel.** Un fonctionnel rédige des spécifications avec Claude pendant trois jours. Chaque soir : « j'arrête là, note où on en est ». Le lendemain, il écrit « Reprends à .claude/reprises/2026-12-10-specifications-facturation.md », et Claude repart des décisions déjà prises, sans les rediscuter.

## Pourquoi ce plugin existe

- **Une longue séance coûte cher.** Chaque réponse de Claude relit tout le contexte de la séance. Plus la séance est longue, plus chaque message coûte. Un `/clear` repart d'une séance vide, mais on perd alors le fil du travail.
- **Reprendre sans tout relire.** Une note courte, écrite avant le `/clear`, dit ce qui est fait, ce qui est décidé et ce qui reste. La séance suivante repart de cette note au lieu de relire l'ancienne conversation.

## Comment s'en servir

Demander la note, par exemple « fais la note avant que je clear » ou « j'arrête là, note où on en est ». Puis faire `/clear` et écrire « Reprends à <chemin de la note> ».

## Comment il marche

### Le skill `note` : écrire la note de reprise

Il se lance quand on veut garder de quoi reprendre le travail dans une autre conversation, même sans les mots « note » ni « clear ». Par exemple : « mets ça de côté pour demain », « de quoi repartir de zéro sans perdre le fil ». Il ne sert pas pour un résumé dans le chat, un CHANGELOG, un README ou une leçon (skill `learning:capture`).

Ce qu'il fait :

- Il écrit un fichier dans `.claude/reprises/` à la racine du projet, nommé `<aaaa-mm-jj>-<sujet>.md`. Une note par conversation : plusieurs conversations peuvent tourner en même temps sans s'écraser. S'il a déjà écrit une note dans la conversation, il la réécrit au même endroit.
- La note suit toujours la même forme : le but, puis « Fait », « Décidé », « En cours », « Reste », « À relire » (5 fichiers au plus), « Ne pas refaire » et « Pièges ». Elle fait 6 000 caractères au plus.
- « Décidé » ne contient que ce que l'utilisateur a dit lui-même. Une idée proposée sans réponse claire va dans « Reste », en « À décider ».
- Aucun mot de passe, clé ou jeton n'y est écrit.

Ce qu'il rend : en deux lignes, le chemin de la note et la phrase à écrire après le `/clear` (« Reprends à <chemin> »).

## Limites

- Les notes à reprendre ne sont pas listées au début d'une séance : il faut donner le chemin de la note.
