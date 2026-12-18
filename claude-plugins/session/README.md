# session

La vie d'une séance avec Claude Code : écrire une note de reprise avant un `/clear`, surveiller le coût de la séance et rappeler au début de la séance les avertissements laissés par les scripts.

## En clair : ce qu'il t'apporte

**État** : en service.

**Pour qui, et quand.**
- Tous ceux qui travaillent longtemps sur un même sujet : une étude sur plusieurs jours, un cahier des charges, une analyse.
- Ceux qui passent d'un poste à l'autre, ou qui mènent plusieurs sujets en parallèle.

**Ce qu'il apporte.**
- Une **note de reprise** courte, écrite avant de vider la séance, toujours dans le même ordre : le but, ce qui est fait, ce qui est décidé, ce qui est en cours, ce qui reste, les pièges.
- Dans la note, la partie « Décidé » ne contient que ce que tu as dit toi-même. Une idée de Claude sans réponse claire reste « à décider ».
- Au début de chaque séance, la liste des notes en attente (sujet et date) : tu choisis laquelle reprendre.
- Des alertes quand la séance passe un seuil de taille ou de coût.
- Aucun mot de passe ni aucune clé dans les notes.

**Ce qu'on peut en attendre.** Une reprise en une phrase (« Reprends à <la note> ») au lieu de relire l'ancienne conversation. Le gain de coût est estimé, pas encore mesuré.

**Cas réel (1ᵉʳ au 13 novembre 2026).** L'analyse de 682 conversations a montré que le coût vient surtout de ce que Claude relit à chaque message, pas de ce qu'il écrit. Repartir d'une séance vide avec une note de reprise réduirait ce qu'il relit d'environ 55 % (estimation). C'est l'origine du plugin.

**Cas réel (4 décembre 2026).** Un travail arrêté sur un poste a été repris sur un autre à partir d'une note de reprise, sans réexpliquer le contexte. Sur ce poste, 48 notes de ce genre ont été écrites pour le catalogue.

**Exemple, fonctionnel.** Un fonctionnel rédige des spécifications avec Claude pendant trois jours. Chaque soir : « j'arrête là, note où on en est ». Le lendemain, Claude affiche « 1 note à reprendre : spécifications du module facturation ». Il répond « Reprends à cette note », et Claude repart des décisions déjà prises, sans les rediscuter.

## Pourquoi ce plugin existe

- **Une longue séance coûte cher.** Chaque réponse de Claude relit tout le contexte de la séance. Plus la séance est longue, plus chaque message coûte. Un `/clear` repart d'une séance vide, mais on perd alors le fil du travail.
- **Reprendre sans tout relire.** Une note courte, écrite avant le `/clear`, dit ce qui est fait, ce qui est décidé et ce qui reste. La séance suivante repart de cette note au lieu de relire l'ancienne conversation.
- **Des avertissements qui dorment.** Les scripts du catalogue notent leurs problèmes dans un fichier. Sans rappel, personne ne les lit.

## Comment s'en servir

- **Pour garder de quoi reprendre :** demander la note, par exemple « fais la note avant que je clear » ou « j'arrête là, note où on en est ». Puis faire `/clear` et écrire « Reprends à <chemin de la note> ».
- **Le reste tourne tout seul** : des hooks surveillent le contexte, listent les notes à reprendre et rappellent les avertissements.
- **Pour vider les avertissements**, une fois lus : dire à Claude « vide les avertissements ».

Après l'installation, l'installateur doit avoir tourné une fois (le skill `setup:install` le lance ; à la main : [INSTALL.md](../../INSTALL.md)), sinon les hooks échouent.

## Comment il marche

### Le skill `note` : écrire la note de reprise

Il se lance quand on veut garder de quoi reprendre le travail dans une autre conversation, même sans les mots « note » ni « clear ». Par exemple : « mets ça de côté pour demain », « de quoi repartir de zéro sans perdre le fil ». Il se lance aussi quand un rappel automatique est là, que la tâche est finie et qu'une décision en attente ou une étape suivante doit rester après le `/clear`. Il ne sert pas pour un résumé dans le chat, un CHANGELOG, un README ou une leçon (skill `learning:capture`).

Ce qu'il fait :

- Il écrit un fichier dans `.claude/reprises/` à la racine du projet, nommé `<aaaa-mm-jj>-<sujet>.md`. Une note par conversation : plusieurs conversations peuvent tourner en même temps sans s'écraser. S'il a déjà écrit une note dans la conversation, il la réécrit au même endroit.
- La note suit toujours la même forme : le but, puis « Fait », « Décidé », « En cours », « Reste », « À relire » (5 fichiers au plus), « Ne pas refaire » et « Pièges ». Elle fait 6 000 caractères au plus.
- « Décidé » ne contient que ce que l'utilisateur a dit lui-même. Une idée proposée sans réponse claire va dans « Reste », en « À décider ».
- Aucun mot de passe, clé ou jeton n'y est écrit.

Ce qu'il rend : en deux lignes, le chemin de la note et la phrase à écrire après le `/clear` (« Reprends à <chemin> »).

### `track-resume-notes.py` : suivre les notes de reprise

Il a deux moments :

- **Au début d'une séance** (au lancement ou après un `/clear`), il cherche le dossier `.claude/reprises/` du projet. Il liste les notes dont la ligne « Statut » vaut « à reprendre », une ligne par note (sujet et date). Claude le dit au début de sa première réponse, sans ouvrir aucune note : c'est l'utilisateur qui choisit laquelle reprendre.
- **À chaque message**, s'il trouve « Reprends à <chemin>.md » et que ce fichier est une note de `.claude/reprises/`, il change sa ligne « Statut : à reprendre » en « Statut : repris ». Rien d'autre ne change dans la note. La note n'est alors plus listée aux séances suivantes.

Il ne bloque jamais rien. Une note qu'il ne peut pas lire est sautée et signalée dans le fichier des avertissements.

### `alert-token-use.py` : alerter quand la séance coûte cher

Il tourne à chaque message. Il ne bloque jamais le message.

- Il affiche une alerte à l'écran quand le contexte passe un palier (100k, 150k, 200k, 300k, 400k jetons) ou quand les jetons relus par la séance, sous-agents compris, passent un palier (50 M, 100 M, 200 M). Une seule fois par palier et par séance.
- Il écrit une ligne par message dans `~/.claude/metrics/tokens-<aaaa-mm-jj>.jsonl` : séance, projet, taille du contexte, nombre d'appels, jetons relus et écrits, sous-agents.
- Il garde les paliers déjà annoncés dans `~/.claude/metrics/thresholds/<séance>.json`.

Pour lire les traces de la séance, il s'appuie sur `count_session_tokens.py`, qui les relit en entier à chaque message et ne garde rien entre deux messages.

### `remind-script-warnings.py` : rappeler les avertissements des scripts

Les scripts du catalogue écrivent une ligne par problème dans `~/.claude/script-warnings.jsonl`. Au début d'une séance (au lancement ou après un `/clear`), ce hook les compte et les regroupe par script. Claude le dit en une ligne au début de sa première réponse, puis fait ce qui est demandé. Le hook n'écrit rien et ne vide rien.

Pour vider le fichier, dire à Claude « vide les avertissements ». Le fichier est alors supprimé, sans rien garder ailleurs. Le script se lance aussi à la main :

- `remind-script-warnings.py list` : les avertissements regroupés.
- `remind-script-warnings.py clear` : vide le fichier, comme ci-dessus.

## Limites

- `track-resume-notes.py` ne fait rien dans les dossiers temporaires des essais `claude plugin eval` ni dans ceux des séances de Claude.
