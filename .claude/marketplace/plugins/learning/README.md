# learning

Garder les leçons apprises en travaillant, au bon endroit et avec la bonne force, une fois que l'utilisateur a dit oui. Une leçon peut aussi être notée pour plus tard, puis reprise à la demande.

## En clair : ce qu'il t'apporte

**État** : en service.

**Pour qui, et quand.** Tous ceux qui travaillent avec Claude, dès qu'ils le reprennent : « pas ça », « je t'avais dit que… », « retiens ça ». Plus on travaille avec Claude, plus le plugin rapporte, parce que les leçons s'accumulent.

**Ce qu'il apporte.**
- Un Claude qui s'adapte à tes façons de faire, séance après séance, sans que tu aies à redire la même consigne.
- Pour chaque leçon : son texte exact, l'endroit où elle sera rangée (pour un seul projet ou pour tous) et sa force (**obligation** quand tu demandes de changer de façon de faire, **piste** pour un goût ou une idée).
- Tu vois la règle avant qu'elle soit écrite : tu peux l'accepter, la modifier, la noter pour plus tard ou la refuser.

**Ce qu'on peut en attendre.**
- Il ne garde que ce que tu acceptes. La mémoire automatique de Claude Code, elle, garde des notes sans demander : voir plus bas pour la couper.
- Une leçon gardée est une consigne, pas une garantie : Claude peut l'oublier. Pour une erreur grave qui revient, le plugin peut proposer un contrôle automatique (un hook).

**Exemple, développeur.** « Non, dans ce projet les dates s'écrivent au format 2026-12-09, pas 09/12/2026. » Claude corrige, puis propose : « Règle : dans ce projet, écrire les dates au format année-mois-jour. Force : obligation. Endroit : ce projet. Je l'ajoute ? » La fois suivante, plus besoin de le redire.

## Pourquoi ce plugin existe

- **Une correction qui ne sert qu'une fois.** Quand l'utilisateur reprend Claude (« pas ça », « j'ai dit que… »), Claude répare l'erreur, mais rien ne l'empêche de la refaire à la séance suivante. Réparer l'erreur ne suffit pas : il faut garder la leçon quelque part où Claude la relira.
- **Une leçon mal écrite fausse toutes les séances suivantes.** Une règle plus forte que ce que l'utilisateur a dit, ou écrite au mauvais endroit, pèse sur tout le travail qui suit. D'où le principe du plugin : rien n'est écrit sans l'accord de l'utilisateur.

## Comment s'en servir

Le skill `capture` se lance tout seul quand l'utilisateur corrige ou réoriente le travail de Claude, même en une phrase. On peut aussi le lancer à la main avec `/learning:capture`, ou en mots :

- « retiens ça : on ne lance pas de formateur dans ce projet » ;
- « liste les leçons notées », « applique les leçons notées ».

## Comment il marche

### Le skill `capture` : proposer une leçon, puis l'écrire après accord

**Quand il se lance.**
- Dès que l'utilisateur corrige ou réoriente Claude, même par un simple reproche (« pas ça », « j'ai dit que… ») : dans la même réponse, après avoir réparé l'erreur.
- Quand l'utilisateur dit « retiens ça » ou « garde cette leçon ».
- Quand une liste de leçons est prête (l'état des lieux d'une rétro, des notes de l'utilisateur) : chaque élément est examiné.
- Quand l'utilisateur demande de lister, d'appliquer ou de reprendre les leçons notées.

**Ce qu'il fait.**
1. Il écrit la leçon en une phrase, au niveau du principe : elle vaut pour tous les cas du même genre, pas seulement pour celui qui a été corrigé. Ce cas-là sert de preuve.
2. Il vérifie que la leçon n'est pas déjà écrite : `CLAUDE.md` perso et du projet, `CLAUDE.local.md`, les rules, et les leçons notées. Si une règle proche existe, il propose de la compléter.
3. Il choisit la force : **obligation** quand l'utilisateur demande à Claude de changer sa façon de faire, **piste** pour un goût ou une idée dite avec réserve. En cas de doute : piste.
4. Il choisit la forme et l'endroit : une ligne d'un `CLAUDE.md`, une rule qui ne se charge que pour certains fichiers, un skill, ou un hook quand un script peut voir l'erreur. Une leçon utile dans tous les projets va dans le `CLAUDE.md` perso ; sinon dans celui du projet.
5. Si la leçon est déjà dans un projet voisin (`../*/CLAUDE.md`), il propose plutôt de la remonter dans le `CLAUDE.md` perso et d'enlever les copies.
6. Il pose ses questions, une leçon à la fois : d'abord la forme, si elle n'est pas évidente, puis ce qu'il faut en faire (ajouter, changer l'endroit ou la force, noter pour plus tard, ne pas ajouter).

**Ce qu'il rend.** Une proposition avec le texte exact de la règle, son endroit, sa force et sa preuve. Après l'accord, il écrit la ligne avec Edit et dit en une ligne ce qui a été écrit, et où. Un hook ou un skill accepté n'est pas écrit tout de suite : il est proposé comme la tâche suivante, avec son test. Une leçon notée pour plus tard va dans `~/.claude/lessons-pending.md`, sur une seule ligne.

## Mémoire automatique de Claude Code : à couper

Ce plugin suppose que la mémoire automatique de Claude Code est coupée. Elle est allumée par défaut.

**Pourquoi.** Avec les deux en même temps, deux systèmes gardent des leçons : le skill `capture`, qui n'écrit rien sans ton accord, et la mémoire automatique de Claude Code, qui garde des notes sans te le demander. Une même correction peut alors être gardée deux fois, et la copie de la mémoire automatique n'a pas ton accord.

**Pour la couper.** Mettre `"autoMemoryEnabled": false` dans `~/.claude/settings.json`, ou passer par le bouton de la mémoire automatique dans `/memory`, qui écrit ce même réglage (doc de Claude Code, pages *Memory* et *Settings reference*).

## Limites

- Les leçons notées pour plus tard ne sont pas rappelées au début d'une séance : pour les voir, demander « liste les leçons notées ».
