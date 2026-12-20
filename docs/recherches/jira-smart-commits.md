# Smart commits Jira

## Question

13/12/2026. La branche `doc` d'Alexis (commit `6788d5c`, `docs/pilotage-soutenance.md`, section « Mise en œuvre ») annonce des smart commits activés. Or `docs/connexion-git-jira.md` (« Ne pas activer automatiquement les transitions Jira/Smart Commits ») dit le contraire. Qu'est-ce que c'est, et qu'est-ce que ça change avec notre façon de fusionner (squash) ?

20/12/2026. Les tickets ne changent pas de statut alors que leurs PR sont fusionnées. Les automatisations du tableau de `docs/pilotage-soutenance.md` existent-elles, et qu'est-ce qui les limite ?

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

### Automatisations (20/12/2026)

- Le 20/12, le projet GF n'avait aucune règle d'automatisation (vu par Gabriel dans *Automation*). Aucun ticket n'avait changé de statut par une règle : GF-38 est resté « À faire » alors que sa branche est poussée (commits du 13/12 au 18/12), et le seul passage de GF-20 en « En cours » a été fait à la main le 10/09 (historiques des tickets, lus avec l'API).
- Les statuts du tableau (`In Progress`, `In Review`, `In Test`) n'existent pas dans le projet. Ses statuts sont « À faire », « Ouvert », « En dev », « En cours de revue », « A tester », « Terminé » et « Annulé » (API, `listJiraStatuses`). Toutes les transitions y sont possibles depuis n'importe quel statut.
- Gabriel a créé trois règles le 20/12 : *Branch created* → « En dev », *Pull request created* → « En cours de revue », *Pull request merged* → « A tester ».
- Déclencheurs : *Branch created*, *Pull request created* et *Pull request merged* existent pour un outil de code relié (« Connect your source code management tool to use this trigger »). Ils agissent sur un ticket dont la clé est incluse (« when a pull request is created that includes a work item key »).
- Action *Transition work item* : « the transition must follow the space's workflow ». Un ticket dont le statut ne permet pas la transition fait échouer la règle.
- Quota de l'offre Free : « 150 per subscription » étapes par mois. Un déclencheur compte pour une étape, une condition fausse aussi (« A condition that evaluates to `false` counts as one step, unless no actions run in the flow »). Un run sans action n'en consomme pas (« Runs with no actions end as `NO_ACTIONS_PERFORMED` and use no steps »). Sans paiement à l'usage, à 100 % : « your automation flows will stop running until usage resets on your usage billing date ».
- Il n'y a pas d'opération dans l'API Atlassian (serveur MCP) pour lire ou créer une règle d'automatisation : une règle se vérifie par son effet, dans l'historique du ticket.

## Sources

- https://support.atlassian.com/jira-cloud-administration/docs/enable-smart-commits/ (lue en entier) : activation, valeur par défaut, mise en garde sur les droits.
- https://support.atlassian.com/jira-software-cloud/docs/process-issues-with-smart-commits/ (lue jusqu'à 40 000 caractères sur 93 000 ; la suite vient d'un résumé, pas d'une lecture mot à mot) : syntaxe, condition sur l'e-mail, commandes exécutées une deuxième fois.
- https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/incorporating-changes-from-a-pull-request/about-pull-request-merges (lue en entier) : « The default message can include the pull request title, pull request description, or commit information, depending on repository settings and the number of commits in the pull request. »
- https://support.atlassian.com/cloud-automation/docs/jira-automation-triggers/ (lue le 20/12/2026) : déclencheurs *Branch created*, *Pull request created*, *Pull request merged*.
- https://support.atlassian.com/cloud-automation/docs/how-is-my-usage-calculated/ (lue le 20/12/2026) : quota par offre, calcul des étapes, arrêt à 100 %.
- https://support.atlassian.com/cloud-automation/docs/transition-an-issue-with-automation/ (lue le 20/12/2026) : l'action *Transition work item* suit le workflow.

## Limites

- Les passages sur les commandes rejouées, sur l'e-mail et sur la syntaxe exacte viennent de la partie résumée de la page Atlassian.
- On ne sait pas si un squash fait sur GitHub rejoue les commandes. C'est probable si le message du squash reprend ceux des commits, ce qui dépend du réglage du dépôt (non lu, `gh` n'a pas accès au dépôt).
- Le réglage réel des smart commits n'est pas vérifié.
- Automatisations : les trois pages Atlassian ont été lues par un sous-agent ; les citations viennent de son rapport. L'offre Jira du site n'est pas connue (Free ou payante), donc le quota qui s'applique non plus. Les pages Atlassian ne disent pas où la clé doit se trouver (nom de branche, commits ou titre de PR) pour que la règle trouve le ticket. Elles ne disent pas non plus si une clé en minuscules (`gf-26`) est reconnue.

## Pourra resservir pour

- L'intégration de la branche `doc` d'Alexis (décisions de la refonte de la config IA, 13/12/2026).
- Le ticket GF-26 (relier Jira et Git) et la DoD (`docs/pilotage-soutenance.md`).
- Une règle d'automatisation Jira à ajouter ou à corriger, ou des tickets qui ne changent plus de statut (quota épuisé).
