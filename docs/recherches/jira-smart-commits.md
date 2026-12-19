# Smart commits Jira

## Question

13/12/2026. La branche `doc` d'Alexis (commit `6788d5c`, `docs/pilotage-soutenance.md`, section « Mise en œuvre ») annonce des smart commits activés. Or `docs/connexion-git-jira.md` (« Ne pas activer automatiquement les transitions Jira/Smart Commits ») dit le contraire. Qu'est-ce que c'est, et qu'est-ce que ça change avec notre façon de fusionner (squash) ?

## Réponse

- Un smart commit est une commande écrite dans le message d'un commit. Une fois le commit poussé, Jira l'exécute sur le ticket dont la clé est dans le message. Il y a trois commandes :
  - `#comment <texte>` ajoute un commentaire au ticket ;
  - `#time 1w 2d 4h 30m` enregistre du temps passé ;
  - `#<transition>` fait passer le ticket à un autre statut. Le nom de la transition sert de commande (`#resolve`, `#close`, `#start-review`), et seule la partie avant le premier espace compte.
- Exemple de la doc : `JRA-123 #time 2d 5h #comment Task completed ahead of schedule #resolve`.
- La doc n'a pas de commande `#transition`. L'exemple de la branche d'Alexis, `#transition "In Review"`, ne suit donc pas cette syntaxe.
- Conditions pour que ça marche :
  - le dépôt est relié à Jira, par exemple avec l'app GitHub for Jira ;
  - le réglage est activé, ce qui est le cas par défaut pour un nouveau dépôt GitHub relié (Settings > Jira apps > DVCS accounts, réservé à un administrateur) ;
  - l'e-mail de l'auteur du commit correspond exactement à un seul utilisateur Jira, qui a le droit de faire l'action. Sinon, la commande échoue sans rien dire, mais le commit passe.
- Mises en garde de la doc :
  - un historique réécrit (`git push --force`, `git merge --squash`) peut exécuter une deuxième fois les mêmes commandes ;
  - attribuer un commit à quelqu'un d'autre, avec son e-mail, peut donner ses droits dans Jira.
- Ce ne sont pas les automatisations Jira. Le tableau d'Alexis (branche créée → `In Progress`, PR créée → `In Review`, PR fusionnée → `In Test`) relève de règles d'automatisation du projet Jira (*Project settings → Automation*), déclenchées par des événements GitHub. Ce sont des réglages distincts.

## Sources

- https://support.atlassian.com/jira-cloud-administration/docs/enable-smart-commits/ (lue en entier) : activation, valeur par défaut, mise en garde sur les droits.
- https://support.atlassian.com/jira-software-cloud/docs/process-issues-with-smart-commits/ (lue jusqu'à 40 000 caractères sur 93 000 ; la suite vient d'un résumé, pas d'une lecture mot à mot) : syntaxe, condition sur l'e-mail, commandes exécutées une deuxième fois.
- https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/incorporating-changes-from-a-pull-request/about-pull-request-merges (lue en entier) : « The default message can include the pull request title, pull request description, or commit information, depending on repository settings and the number of commits in the pull request. »

## Limites

- Les passages sur les commandes rejouées, sur l'e-mail et sur la syntaxe exacte viennent de la partie résumée de la page Atlassian.
- On ne sait pas si un squash fait sur GitHub rejoue les commandes. C'est probable si le message du squash reprend ceux des commits, ce qui dépend du réglage du dépôt (non lu, `gh` n'a pas accès au dépôt).
- Le réglage réel de Jira (smart commits, automatisations) n'est pas vérifié : le MCP Jira n'est pas encore connecté.

## Pourra resservir pour

- L'intégration de la branche `doc` d'Alexis (décisions de la refonte de la config IA, 13/12/2026).
- Le ticket GF-26 (relier Jira et Git) et la DoD (`docs/pilotage-soutenance.md`).
