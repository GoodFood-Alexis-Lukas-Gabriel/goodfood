# learning

Garder les leçons apprises en travaillant, au bon endroit et avec la bonne force, une fois que l'utilisateur a dit oui. Une leçon peut aussi être notée pour plus tard : un rappel la signale au début de la séance suivante.

## En clair : ce qu'il t'apporte

**État** : en service.

**Pour qui, et quand.** Pour l'instant, ceux qui codent ou contribuent au catalogue, dès qu'ils reprennent Claude : « pas ça », « je t'avais dit que… », « retiens ça ». Plus on travaille avec Claude, plus le plugin rapporte, parce que les leçons s'accumulent.

**Ce qu'il apporte.**
- Un Claude qui s'adapte à tes façons de faire, séance après séance, sans que tu aies à redire la même consigne.
- Pour chaque leçon : son texte exact, l'endroit où elle sera rangée (pour un seul projet ou pour tous) et sa force (**obligation** quand tu demandes de changer de façon de faire, **piste** pour un goût ou une idée).
- Tu vois la règle avant qu'elle soit écrite : tu peux l'accepter, la modifier, la noter pour plus tard ou la refuser.
- Les leçons notées pour plus tard sont rappelées au début de chaque séance.

**Ce qu'on peut en attendre.**
- Il ne garde que ce que tu acceptes. C'est pourquoi l'installation coupe la mémoire automatique de Claude, qui garde des notes sans demander.
- Le rappel compte les leçons en attente sans les détailler : pour les voir, demander « liste les leçons notées ».
- Une leçon gardée est une consigne : Claude la suit dans la grande majorité des cas, sans garantie absolue. Pour une erreur grave qui revient, le plugin peut proposer un contrôle automatique.

**Cas réel (début novembre 2026).** Dans un projet sans code, la mémoire automatique de Claude avait transformé une simple suggestion en règle imposée, appliquée ensuite partout. D'où les deux principes du plugin : rien n'est retenu sans accord, et chaque leçon a une force.

**Cas réel (4 novembre 2026).** Première leçon gardée avec le plugin : « quand tu proposes plusieurs solutions, détaille chacune ». Claude a proposé le texte, l'endroit et la force, sans rien écrire avant l'accord. La règle s'applique depuis à toutes les séances.

**Cas réel (28 novembre 2026).** Bloqué par un site web, Claude s'est rabattu sur une source non vérifiée, alors que le projet avait déjà un moyen d'ouvrir ce site. La leçon a été gardée pour que l'erreur ne revienne pas.

**Exemple, développeur.** « Non, dans ce projet les dates s'écrivent au format 2026-12-09, pas 09/12/2026. » Claude corrige, puis propose : « Règle : dans ce projet, écrire les dates au format année-mois-jour. Force : obligation. Endroit : ce projet. Je l'ajoute ? » La fois suivante, plus besoin de le redire.

## Pourquoi ce plugin existe

- **Une correction qui ne sert qu'une fois.** Quand l'utilisateur reprend Claude (« pas ça », « j'ai dit que… »), Claude répare l'erreur, mais rien ne l'empêche de la refaire à la séance suivante. Réparer l'erreur ne suffit pas : il faut garder la leçon quelque part où Claude la relira.
- **Une leçon mal écrite fausse toutes les séances suivantes.** Une règle plus forte que ce que l'utilisateur a dit, ou écrite au mauvais endroit, pèse sur tout le travail qui suit. D'où le principe du plugin : rien n'est écrit sans l'accord de l'utilisateur.
- **Une leçon notée pour plus tard est vite oubliée.** Sans rappel, elle reste dans son fichier et personne n'y revient.

## Comment s'en servir

Le skill `capture` se lance tout seul quand l'utilisateur corrige ou réoriente le travail de Claude, même en une phrase. On peut aussi le lancer à la main avec `/learning:capture`, ou en mots :

- « retiens ça : on ne lance pas de formateur dans ce projet » ;
- « liste les leçons notées », « applique les leçons notées ».

Après l'installation, l'installateur doit avoir tourné une fois (le skill `setup:install` le lance ; à la main : [INSTALL.md](../../INSTALL.md)), sinon les hooks échouent.

## Comment il marche

### Le skill `capture` : proposer une leçon, puis l'écrire après accord

**Quand il se lance.**
- Dès que l'utilisateur corrige ou réoriente Claude, dans la même réponse, après avoir réparé l'erreur. Par exemple : « Dans le menu audio, le curseur est resté bleu fixe alors que je t'avais demandé la couleur du thème. Tu le refais. »
- Quand l'utilisateur dit « retiens ça » ou « garde cette leçon ».
- Quand une liste de leçons est prête (l'état des lieux d'une rétro, des notes de l'utilisateur) : chaque élément est examiné.
- Quand l'utilisateur demande de lister, d'appliquer ou de reprendre les leçons notées.

**Ce qu'il fait.**
1. Il écrit la leçon en une phrase, au niveau du principe : elle vaut pour tous les cas du même genre, pas seulement pour celui qui a été corrigé. Ce cas-là sert de preuve.
2. Il vérifie que la leçon n'est pas déjà écrite : `CLAUDE.md` perso et du projet, `CLAUDE.local.md`, les rules, et les leçons notées. Si une règle proche existe, il propose de la compléter.
3. Il choisit la force : **obligation** quand l'utilisateur demande à Claude de changer sa façon de faire, **piste** pour un goût ou une idée dite avec réserve. En cas de doute : piste.
4. Il choisit la forme et l'endroit : une ligne d'un `CLAUDE.md`, une rule qui ne se charge que pour certains fichiers, un skill, ou un hook quand un script peut voir l'erreur. Une leçon utile dans tous les projets va dans le `CLAUDE.md` perso ; sinon dans celui du projet.
5. Si la leçon est déjà dans un autre projet (`~/Projects/*/CLAUDE.md`), il propose plutôt de la remonter dans le `CLAUDE.md` perso et d'enlever les copies.
6. Il pose ses questions, une leçon à la fois : d'abord la forme, si elle n'est pas évidente, puis ce qu'il faut en faire (ajouter, changer l'endroit ou la force, noter pour plus tard, ne pas ajouter).

**Ce qu'il rend.** Une proposition avec le texte exact de la règle, son endroit, sa force et sa preuve. Après l'accord, il écrit la ligne avec Edit et dit en une ligne ce qui a été écrit, et où. Un hook ou un skill accepté n'est pas écrit tout de suite : il est proposé comme la tâche suivante, avec son test. Une leçon notée pour plus tard va dans `~/.claude/lessons-pending.md`, sur une seule ligne.

### `remind-pending-lessons.py` : rappeler les leçons notées

Il tourne au début d'une séance et après un `/clear`. Il compte les leçons de `~/.claude/lessons-pending.md`. S'il y en a, il demande à Claude de le dire en une ligne au début de sa première réponse, avec le nombre de leçons qui ont déjà une décision de l'utilisateur et le nombre de lignes mal formées.

Il n'applique aucune leçon et n'écrit aucun fichier. Il ne bloque jamais rien. Il se tait s'il n'y a aucune leçon, et dans les dossiers d'essai de `claude plugin eval` et les dossiers temporaires de Claude. Si le fichier existe mais ne se lit pas, un message le signale.

### `check-pending-lesson-format.py` : refuser une leçon notée mal écrite

Il tourne avant un Write ou un Edit d'un fichier nommé `lessons-pending.md`, et ne contrôle que `~/.claude/lessons-pending.md`. Il contrôle chaque ligne nouvelle ou changée : une seule ligne par leçon, sous la forme `- <date> · <projet> · <leçon> · [Choix : <décision> · ]Preuve : <preuve>`, sans « · » dans un champ, sans champ vide. Une ligne vide ou un titre passent.

Si une ligne est mal écrite, l'écriture est refusée et Claude reçoit la raison pour corriger. Les lignes anciennes ne sont pas contrôlées : retirer une leçon n'est jamais bloqué par une vieille ligne mal écrite.

Quand il ne peut pas juger (entrée illisible, fichier absent pour un Edit), il laisse passer. S'il plante, dépasse son délai de 5 s ou ne trouve pas le module commun (copie `_shared/` absente : plugin incomplet), l'écriture est refusée. Limite : si `~/.claude/lessons-pending.md` est un lien vers un fichier d'un autre nom, une modification du fichier visé n'est pas contrôlée.

### `build-free-answer-histories.py` : préparer les tests du skill

Un outil pour qui modifie le skill, pas un hook. Il met le texte actuel de `SKILL.md` dans les conversations de départ de certains tests (`evals/free-answer-*`). À relancer après chaque changement de `SKILL.md`, avant de lancer ces tests :

```
python3 -I plugins/learning/scripts/build-free-answer-histories.py
```

## Mémoire automatique de Claude Code : à couper

Ce plugin suppose que la mémoire automatique de Claude Code est coupée (`"autoMemoryEnabled": false` dans `~/.claude/settings.json`).

**Pourquoi.** Avec les deux en même temps, deux systèmes gardent des leçons : le skill `capture`, qui n'écrit rien sans ton accord, et la mémoire automatique de Claude Code, qui garde des notes sans te le demander. Une même correction peut alors être gardée deux fois, et la copie de la mémoire automatique n'a pas ton accord.

**À l'activation de `learning`.** L'installateur, avec `--apply` (le skill `setup:install` le lance ; à la main : [INSTALL.md](../../INSTALL.md)), met `autoMemoryEnabled` à `false` quand `learning` est installé et actif. Sa ligne `auto_memory` dit la raison avant d'écrire (« learning garde déjà les leçons, avec ton accord ; la mémoire automatique en garderait aussi, sans te le demander »), et le skill `install` du plugin `setup` te la redit avant ton accord.

**À la désactivation de `learning`.** Rien ne se passe tout seul : Claude Code n'a pas de signal quand on coupe un plugin. La mémoire automatique reste coupée, et l'installateur ne la rallume jamais. Quand `learning` est installé mais coupé, la ligne `auto_memory` le dit : elle sert à Claude Code à garder seul des notes d'une séance à l'autre, et pour la rallumer il faut mettre `"autoMemoryEnabled": true` dans `~/.claude/settings.json`. Remettre `learning`, puis relancer `--apply`, la recoupe.

**Si tu veux la garder malgré `learning`.** Mets `"autoMemoryEnabled": true` après l'installation. Chaque nouveau `install.py --apply` la recoupera tant que `learning` est actif.

**Pour les demandes d'accord.** Le skill `capture` écrit avec Edit. La liste de demandes d'accord recommandée (`install.py --apply --permissions`) fait demander ton accord à Claude avant toute modification d'un `CLAUDE.md`, de `settings.json` ou de `lessons-pending.md` : c'est le filet qui garde la règle « rien n'est écrit sans ton accord » même quand Claude n'a pas lancé le skill.

## Réglages

Les deux hooks se coupent avec la variable d'environnement `PENDING_LESSONS_HOOK=0`.

## Limites

- Le rappel ne fait que compter : il ne dit pas quelles leçons attendent. Pour les voir, demander « liste les leçons notées ».
- Le contrôle du format ne voit que les écritures faites avec Write ou Edit. Un fichier changé par une commande n'est pas contrôlé.
