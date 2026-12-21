# Smart commits Jira

## Question

13/12/2026. La branche `doc` d'Alexis (commit `6788d5c`, `docs/pilotage-soutenance.md`, section « Mise en œuvre ») annonce des smart commits activés. Or `docs/connexion-git-jira.md` (« Ne pas activer automatiquement les transitions Jira/Smart Commits ») dit le contraire. Qu'est-ce que c'est, et qu'est-ce que ça change avec notre façon de fusionner (squash) ?

20/12/2026. Les tickets ne changent pas de statut alors que leurs PR sont fusionnées. Les automatisations du tableau de `docs/pilotage-soutenance.md` existent-elles, et qu'est-ce qui les limite ?

21/12/2026. GF-34 et GF-40 sont passés à « A tester » sans qu'aucun de leurs travaux soit fusionné. Où l'appli GitHub for Jira cherche-t-elle les clés d'une PR, et comment limiter les règles au ticket de la PR ?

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

### Clés lues dans une PR, et condition des règles (21/12/2026)

- Le 20/12 à 23:26, la fusion de la PR #24 (GF-20) a fait passer GF-34 et GF-40 à « A tester » par la règle *Pull request merged*. La branche et le titre de #24 ne portaient que GF-20 ; sa description citait « GF-34 à GF-40 ». GF-35 à GF-39 n'ont pas bougé (historiques des tickets, lus avec l'API). GF-34 et GF-40 ont été remis à « À faire » le 21/12, avec un commentaire.
- L'appli GitHub for Jira cherche les clés d'une PR dans son titre, le nom de sa branche **et** sa description : `` jiraIssueKeyParser(`${prTitle}\n${head?.ref}\n${body}`) `` (`src/transforms/transform-pull-request.ts`, ligne 95). La doc Atlassian ne parle que du titre et de la branche. Pour un commit, seul le message est lu ; pour une branche, seul son nom.
- L'expression qui trouve les clés ignore la casse (drapeau `i`, `src/util/jira-utils.ts`, ligne 85) : `gf-26` est lu comme GF-26, alors que la doc Atlassian demande des majuscules. Sont lus aussi : une clé entre accents graves, dans un bloc de code ou dans un lien. Ne sont pas lus : `GF 34` (sans tiret) et `GF-034` (zéro en tête). Une plage « GF-34 à GF-40 » ne cite que ses deux bornes : c'est ce qui s'est passé avec #24.
- Une règle à déclencheur de PR s'exécute une fois pour chaque ticket relié à la PR (deux fils de la communauté Atlassian ; la doc officielle ne le dit pas).
- Aucun réglage de l'appli ne permet d'ignorer la description : la demande existe chez Atlassian (JRACLOUD-98420), sans suite.
- Parade retenue le 21/12 : Gabriel a ajouté une condition « {{smart values}} » aux règles *Pull request created* et *Pull request merged*, avant l'action : `{{pullRequest.sourceBranch}}` contient `{{issue.key}}-`. La règle ne fait bouger que le ticket dont la clé, suivie d'un tiret, est dans le nom de la branche. Le tiret évite qu'une branche `feat/GF-41-…` fasse bouger GF-4. *Branch created* n'en a pas besoin : elle ne lit que le nom de la branche.
- Conséquence : une PR dont la branche ne suit pas la forme `<type>/GF-<n>-<sujet>` de `docs/git-conventions.md` ne fait plus bouger son ticket, même si son titre porte la clé.
- Quota : pour un ticket cité seulement dans la description, la condition est fausse et aucune action ne tourne ; ce run ne consomme donc pas d'étape (`DÉDUIT` de la page sur le calcul des étapes, citée plus haut).
- Essai du 21/12, sur la PR #28 qui ajoute cette section (branche `docs/GF-26-jira-rule-condition`), dont la description cite exprès GF-86, déjà « Terminé ». Au push, « Automation for Jira » a fait passer GF-26 de « A tester » à « En dev » (23:04:15, heure de Paris) ; à l'ouverture, de « En dev » à « En cours de revue » (23:04:58). GF-86 est resté « Terminé », alors que Jira le relie bien à une PR ouverte (`development[pullrequests].open > 0`, et #28 était la seule PR ouverte du dépôt). À la fusion, GF-26 est passé de « En cours de revue » à « A tester » (23:11:49), et GF-86 est encore resté « Terminé ». La condition marche à l'ouverture et à la fusion d'une PR.

## Sources

- https://support.atlassian.com/jira-cloud-administration/docs/enable-smart-commits/ (lue en entier) : activation, valeur par défaut, mise en garde sur les droits.
- https://support.atlassian.com/jira-software-cloud/docs/process-issues-with-smart-commits/ (lue jusqu'à 40 000 caractères sur 93 000 ; la suite vient d'un résumé, pas d'une lecture mot à mot) : syntaxe, condition sur l'e-mail, commandes exécutées une deuxième fois.
- https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/incorporating-changes-from-a-pull-request/about-pull-request-merges (lue en entier) : « The default message can include the pull request title, pull request description, or commit information, depending on repository settings and the number of commits in the pull request. »
- https://support.atlassian.com/cloud-automation/docs/jira-automation-triggers/ (lue le 20/12/2026) : déclencheurs *Branch created*, *Pull request created*, *Pull request merged*.
- https://support.atlassian.com/cloud-automation/docs/how-is-my-usage-calculated/ (lue le 20/12/2026) : quota par offre, calcul des étapes, arrêt à 100 %.
- https://support.atlassian.com/cloud-automation/docs/transition-an-issue-with-automation/ (lue le 20/12/2026) : l'action *Transition work item* suit le workflow.
- https://github.com/atlassian/github-for-jira/blob/21318484a0be98c2d842d8135c489a1b471a53f4/src/transforms/transform-pull-request.ts#L89-L101 (lu le 21/12/2026) : clés cherchées dans le titre, la branche et la description d'une PR.
- https://github.com/atlassian/github-for-jira/blob/21318484a0be98c2d842d8135c489a1b471a53f4/src/util/jira-utils.ts#L84-L122 (lu le 21/12/2026 ; l'expression a été essayée avec Node sur nos cas, dont « GF-34 à GF-40 ») : forme des clés reconnues, casse ignorée.
- https://support.atlassian.com/jira-software-cloud/docs/reference-issues-in-your-development-work/ (lue le 21/12/2026) : la doc ne cite que le titre de la PR et le nom de la branche, et demande des majuscules.
- https://support.atlassian.com/cloud-automation/docs/jira-smart-values-development/ (lue le 21/12/2026) : `{{pullRequest.sourceBranch}}`, `{{pullRequest.title}}` ; « These smart values are only available for the Pull request created, Pull request declined and Pull request merged triggers. »
- https://support.atlassian.com/cloud-automation/docs/jira-automation-conditions/ (lue le 21/12/2026) : condition « {{smart values}} » (« Compares two values, using smart values and regular expressions »), opérateur « Contains ».
- https://community.atlassian.com/forums/Jira-questions/Run-automation-rule-for-all-merged-issues-and-once-for-the/qaq-p/2395337 et https://community.atlassian.com/forums/Jira-questions/Using-trigger-quot-When-Pull-request-created-quot-how-can-you/qaq-p/1642994 (lus le 21/12/2026) : une exécution par ticket relié ; le second propose de comparer la clé du ticket dans une condition.
- https://jira.atlassian.com/browse/JRACLOUD-98420 (lue le 21/12/2026) : « When mentioning an work item key in pull request description, this is also triggering workflow triggers. » Demande d'un réglage, « Gathering Interest », non résolue.

## Limites

- Les passages sur les commandes rejouées, sur l'e-mail et sur la syntaxe exacte viennent de la partie résumée de la page Atlassian.
- On ne sait pas si un squash fait sur GitHub rejoue les commandes. C'est probable si le message du squash reprend ceux des commits, ce qui dépend du réglage du dépôt (non lu, `gh` n'a pas accès au dépôt).
- Le réglage réel des smart commits n'est pas vérifié.
- Automatisations : les trois pages Atlassian ont été lues par un sous-agent ; les citations viennent de son rapport. L'offre Jira du site n'est pas connue (Free ou payante), donc le quota qui s'applique non plus. Les pages Atlassian ne disent pas où la clé doit se trouver, ni si une clé en minuscules est reconnue : la réponse vient du code de l'appli (section du 21/12).
- Ce code est celui du dernier commit public (`21318484`) du dépôt `atlassian/github-for-jira`, déprécié et vidé le 28/01/2026 au profit d'un dépôt privé. La version qui tourne aujourd'hui a pu changer (`INCONNU`). Le fait du 20/12 (GF-34 et GF-40 bougent, pas GF-35 à GF-39) colle exactement avec ce code.
- La condition des règles vient des briques de la doc et d'une réponse de la communauté ; elle a été essayée le 21/12 à l'ouverture et à la fusion d'une PR. Le passage de GF-26 à la fusion montre que `{{pullRequest.sourceBranch}}` est encore rempli à ce moment-là. Il reste à voir si « Contains » tient compte de la casse (sans effet tant que les branches portent la clé en majuscules, ce que vérifie `pr-lint.yml`).
- Les pages et les fils de la section du 21/12 ont été lus par un sous-agent ; le code de `transform-pull-request.ts` a été relu à la ligne près.

## Pourra resservir pour

- L'intégration de la branche `doc` d'Alexis (décisions de la refonte de la config IA, 13/12/2026).
- Le ticket GF-26 (relier Jira et Git) et la DoD (`docs/pilotage-soutenance.md`).
- Une règle d'automatisation Jira à ajouter ou à corriger, ou des tickets qui ne changent plus de statut (quota épuisé).
- Un ticket qui change de statut sans raison : chercher sa clé dans la description d'une PR (« Dépend de », « Bloque »).
