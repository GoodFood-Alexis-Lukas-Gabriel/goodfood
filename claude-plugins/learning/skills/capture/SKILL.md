---
name: capture
description: "Utiliser dès que je corrige ou réoriente ton travail, même en une phrase, même sans parler de leçon et même quand la tâche semble finie : un reproche (« tu le reproduis », « j'ai dit que… », « pas ça »), une consigne que je dois redire, un travail que je te fais défaire. Réparer l'erreur ne suffit pas : ce skill se lance dans la même réponse. Aussi pour « retiens ça » ou « garde cette leçon », une liste de leçons prête (l'état des lieux d'une rétro, mes notes), et quand je demande d'appliquer, de lister ou de reprendre les leçons notées. Propose chaque leçon avec son texte exact, sa forme et son endroit (ligne d'un CLAUDE.md, rule, skill ou hook) et sa force (obligation ou piste), à appliquer tout de suite ou à noter pour plus tard, et n'écrit rien sans mon accord. Propose aussi de remonter dans mon CLAUDE.md perso une leçon déjà gardée dans un autre projet."
metadata:
  version: 0.19.0
  sources: "La remontée au deuxième projet : continuous-learning-v2 (ECC, affaan-m/everything-claude-code). Forme et endroit : la grille de la doc de Claude Code (memory, features-overview, best-practices) et la « forme la moins chère qui empêche l'erreur de revenir » de Compound Engineering (EveryInc, ce-compound). Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Retenir une leçon

## But
Garder une leçon apprise en travaillant, au bon endroit et avec sa force, une fois que j'ai dit oui.

**Principe :** rien n'est écrit sans ma réponse. Une proposition coûte une question ; une leçon fausse, ou plus forte que ce que j'ai dit, fausse toutes les sessions suivantes. Claude peut repérer une leçon seul, mais il ne l'écrit jamais directement : elle passe toujours par ce skill.

## Quand
- **Dès qu'un candidat est repéré**, dans la même réponse, après avoir fini ce que je demandais (par exemple réparer l'erreur que je signale). Sans attendre la fin de la tâche : une correction courte, sur une tâche qui semble finie, compte. Réparer l'erreur ne remplace pas la leçon. Plusieurs candidats : le plus fort d'abord, un à la fois.
- **Tout de suite** quand je dis « retiens ça ».
- **Quand une liste de leçons est prête** : l'état des lieux d'une rétro, mes notes. Chaque élément est un candidat.
- **Quand je demande d'appliquer, de lister ou de reprendre les leçons notées** : section « Leçons notées ».

Un candidat, c'est :
- une correction ou une réorientation de ma part (le signal le plus fort). Elle peut porter sur le comportement de Claude, la forme de ses réponses (format, longueur, mots) ou sa façon de travailler, même sans « retiens ça » et même sous forme de simple reproche (« tu le reproduis », « j'ai dit que… ») ;
- la même erreur ou la même consigne vue une deuxième fois.

## Étapes
1. **Écrire le candidat** en une phrase : la situation, quoi faire, et la preuve (ce qui s'est passé, la date, le projet, l'élément corrigé avec mes mots). La règle est écrite au niveau du principe : elle vaut pour tous les éléments du même genre que celui que j'ai corrigé, pas pour lui seul ; l'élément corrigé est la preuve, pas le sujet. Elle ne va pas jusqu'à une raison que je n'ai pas donnée. Si je dis « le rapport de mars pour Paul, en PDF » : mauvais : « Le rapport de mars s'envoie en PDF. » Bon : « Un rapport que j'envoie à quelqu'un s'envoie en PDF. »
   La règle commence par le moment où elle sert (« Avant de… », « Quand… », « Après… »), comme le « Utiliser quand… » (« Use when ») d'une description de skill, puis dit l'action attendue, pas un interdit seul : un « ne fais pas » dit ce qu'on fait à la place (« ne lance rien, dis-le en une ligne »). Quand un cas proche peut prêter à confusion, elle dit aussi où elle ne s'applique pas (« Pas pour… »). Mauvais : « Ne pousse pas sans relire le diff. » Bon : « Avant de pousser : relis le diff. Pas pour : une branche de brouillon poussée pour la sauvegarder. »
2. **Filtrer.** Lire d'abord mon `CLAUDE.md` perso (`~/.claude/CLAUDE.md`) et ceux du projet (`CLAUDE.md`, et `CLAUDE.local.md` s'il existe), et les rules s'il y en a (`~/.claude/rules/`, `.claude/rules/` du projet), et mes leçons notées (`~/.claude/lessons-pending.md`, s'il existe). Une leçon déjà notée : le dire en une ligne, sans la noter une deuxième fois. Ne jamais supposer qu'une règle existe, même si je dis « je t'ai déjà fait changer ça » : la chercher ; si elle manque, c'est une leçon. Écarter la leçon si elle y est déjà ; si une entrée proche existe, proposer de la compléter plutôt que d'en ajouter une. Écarter aussi :
   - ce qui ne vaut que pour cette session ;
   - ce qui redit le code ou les fichiers du projet ;
   - un goût qu'un skill du projet garde déjà ailleurs (par exemple le profil de la cuisine).
3. **Choisir la force**, d'après le sens de ma demande, pas d'après des mots précis.
   - **Obligation** : je demande à Claude de changer sa façon de faire, pour toutes les fois suivantes. Par exemple une correction de comportement, une demande de format ou de forme, une façon de travailler. Ce que j'ai corrigé deux fois en fait aussi partie.
   - **Piste** : un goût, une idée, quelque chose qui m'a plu une fois, ou que je dis avec réserve (« peut-être », « pourquoi pas »). Claude la propose, il ne l'impose jamais.
   - En cas de doute entre une demande et un goût : piste.
4. **Choisir la forme et l'endroit**, avec deux regards, puis les comparer.
   - **La grille (doc de Claude Code) : quand la leçon sert-elle ?**
     - à chaque session → une ligne d'un `CLAUDE.md`. Il est lu dans chaque session : une ligne courte ;
     - seulement quand Claude touche certains fichiers → une rule avec `paths` (`.claude/rules/` du projet, ou `~/.claude/rules/` pour tous mes projets), chargée seulement à ce moment-là. Ses chemins se lisent depuis le dossier où la session est lancée, même pour une rule de mon profil, et un plugin ne porte pas de rules : une rule ne peut pas viser un dossier précis touché depuis d'autres projets, comme le catalogue (essai du 04/11). Pour ça → un hook, de mon profil ou d'un plugin du catalogue : il voit le chemin complet ;
     - une procédure en plusieurs étapes, ou un savoir qui sert rarement → un skill, ou le skill qui fait déjà cette tâche ;
     - le comportement fautif est celui d'un skill qui existe déjà → modifier ce skill, proposé comme la tâche suivante avec son test, à côté des autres formes ;
     - à suivre sans exception, à un moment précis → un hook.
   - **Compound Engineering : quelle est la forme la moins chère qui empêche l'erreur de revenir ?** Si un script peut voir l'erreur (une commande lancée, un fichier changé sans un autre, un texte qui manque) → un contrôle automatique : un hook, ou un test `claude plugin eval` pour un skill. Sinon → une ligne de texte. Un contrôle n'est gardé que s'il est testé : il réagit sur le cas de l'erreur et se tait sur le cas normal.
   - **Comparer.** Même forme → les deux regards d'accord la justifient (une ligne à l'étape 6). Formes différentes → l'étape 6 pose d'abord la question de la forme et les montre toutes les deux, chacune avec son pour et son contre : ce qu'elle charge à chaque session, le travail pour la construire et la tester, sa sûreté (un texte peut être oublié, un contrôle non).
   - Une piste reste une ligne de texte : elle se propose, elle ne devient jamais un hook ni un contrôle.
   - **L'endroit** d'une ligne ou d'une rule : *est-ce que ça servirait dans tous mes projets ?* Oui → mon `CLAUDE.md` perso, ou `~/.claude/rules/`. Non, ou en cas de doute → ceux du projet ; si le `CLAUDE.md` du projet est partagé avec d'autres personnes, son `CLAUDE.local.md`.
5. **Chercher les copies.** Si l'endroit choisi est le projet, chercher la même leçon (le même sens, pas forcément les mêmes mots) dans `~/Projects/*/CLAUDE.md` et `~/Projects/*/CLAUDE.local.md`. Si un autre projet l'a déjà, proposer plutôt de la remonter dans mon `CLAUDE.md` perso et d'enlever les copies, en citant chacune (fichier et ligne).
6. **Demander**, une leçon à la fois, avec `AskUserQuestion` (sans l'outil : en texte, puis attendre). Deux questions, l'une après l'autre.
   - **Question 1 : la forme.** Posée seulement quand les deux regards ne sont pas d'accord, ou quand la forme n'est pas une ligne de texte (un hook, un skill). Sinon, passer à la question 2. Elle montre :
     - les **regards**, avec leurs questions plutôt que leurs noms : « Quand la leçon sert-elle ? » et « Un script peut-il voir l'erreur ? ». S'ils sont d'accord, une seule ligne ; sinon une ligne chacun ;
     - la forme **recommandée** : une phrase « telle forme plutôt que telle autre, parce que… » qui compare les deux pour cette leçon (les avantages listés ne suffisent pas) ;
     - les **choix** : la forme recommandée en premier avec `(Recommandé)`, puis l'autre forme, chacune avec son pour et son contre. Pas encore de choix d'action.
   - **Question 2 : que faire de la forme choisie.** Le gabarit, un champ par ligne, sans en ajouter :
     - **Compris** : seulement après une réponse libre avec une remarque : une ligne qui dit ce que j'ai compris ;
     - **Regards** : une ligne, seulement si la question 1 n'a pas été posée ;
     - **Règle** : le texte exact, tel qu'il sera écrit (pour un hook ou un skill : ce qu'il fait, et quand) ;
     - **Endroit, force** ;
     - **Preuve** : le texte, le fichier de preuves où elle ira (créé s'il manque) et sa section par son nom (la même que celle de la règle : « section Tests ») ;
     - **En plus** : une phrase à part : ce que la règle couvre en plus de l'élément corrigé (ou « rien de plus » si elle ne couvre que lui).
   - **Choix de la question 2**, toujours quatre :
     - une ligne ou une rule : `Ajouter tel quel (Recommandé)`, `Changer l'endroit ou la force`, `Noter pour plus tard`, `Ne pas ajouter` ;
     - un hook ou un skill : `Construire comme tâche suivante, avec son test (Recommandé)`, `Changer l'endroit ou la force`, `Noter pour plus tard`, `Ne pas ajouter` ;
     - une remontée : `Remonter et enlever les copies (Recommandé)`, `Garder seulement dans ce projet`, `Noter pour plus tard`, `Ne pas ajouter`.

     `Noter pour plus tard` : la leçon attend que je demande de l'appliquer (section « Leçons notées »). L'outil n'accepte que 4 choix au plus. Pour reformuler, j'utilise `Autre` (texte libre), que l'outil ajoute seul.
   - **Réponse libre (`Autre`)**, à chaque question : elle se lit comme une phrase entière : un verdict (oui, non, plus tard), une remarque, ou les deux. Si le verdict est clair et sans remarque, je l'applique sans reposer la question. Un « non » seul à la question 1 n'est pas clair (pas cette forme, ou pas de leçon) : je demande lequel, en une question courte. S'il y a une remarque, je dis en une ligne ce que j'ai compris, puis :
     - elle restreint la règle (« seulement pour ce projet ») : la règle descend au niveau que j'ai donné, sans l'élargir ; l'endroit est recalculé (« est-ce que ça servirait dans tous mes projets ? ») et les étapes 2 et 5 sont refaites pour ce nouvel endroit ;
     - elle change la forme : retour à la question 1 ;
     - elle change le texte, l'endroit ou la force : je réécris la règle au niveau du principe avec la remarque et je refais les champs qu'elle change (règle, en plus, recommandé, choix : une piste n'a qu'une forme) ;

     puis je repose la même question. Rien n'est écrit avant mon accord sur le nouveau texte, même si la phrase commence par « oui ».
7. **Écrire** seulement ce qui est accepté, avec Edit (une demande de permission est normale : ces fichiers sont protégés). Une ligne d'un `CLAUDE.md` ou d'une rule (une rule nouvelle se crée avec son champ `paths`). Un hook, un contrôle ou un skill acceptés ne s'écrivent pas ici : les proposer comme la tâche suivante (dessiner, essayer, tester), avec la leçon comme demande. Une ligne par leçon, dans la section qui parle du même sujet, sinon à la fin, sans réécrire mes phrases :
   - obligation : `- <la règle>`
   - piste : `- Piste : <l'idée>. À proposer, jamais à imposer.`

   **La preuve n'entre jamais dans un fichier injecté dans le contexte** (`CLAUDE.md`, rule, `SKILL.md`) : ni date, ni citation, ni parenthèse. Elle s'écrit, avec Edit, dans le fichier de preuves que le fichier d'instructions nomme (le `CLAUDE.md` perso : `~/.claude/preuves.md`), Le fichier de preuves reprend la structure du fichier d'instructions : mêmes sections (`## Tests`), et la preuve va dans la section où est la règle (`### <début de la règle>`, puis `- <date> : <preuve courte>`). Si le fichier d'instructions n'en nomme aucun : créer `preuves.md` à côté de lui, avec ses sections, et proposer en même temps d'ajouter à ce fichier une ligne de renvoi (« Les preuves des règles de ce fichier sont dans `preuves.md`, rangé par les mêmes sections. Ne le lis que si je conteste une règle. »). Règle d'un skill : la preuve va dans le `HISTORY.md` du skill, qui n'est pas injecté.

   Une leçon notée s'écrit à la place dans `~/.claude/lessons-pending.md`, avec Edit (le créer avec Write s'il manque, titre `# Leçons notées`), une ligne par leçon : `- <date AAAA-MM-JJ> · <projet> · <la leçon en une phrase> · Choix : <ma décision> · Preuve : <mes mots>`. Pas de « · » dans un champ (écrire « ; »), preuve sur une seule ligne, sans tiret en début de ligne. `Choix` n'existe que si j'ai décidé quelque chose : ma réponse à la question 1, un endroit ou une force changés, ou une attente écrite en réponse libre, avec sa condition ou sa date. Une forme ou une force seulement proposée n'est pas une décision, et « Noter pour plus tard » n'en est pas une non plus. Le rappel de début de séance lit les libellés `Choix :` et `Preuve :` : ne pas les changer.

   Puis dire en une ligne ce qui a été écrit, et où ; pour une leçon notée, avec le texte de `Choix` (ou « sans Choix »).

## Leçons notées
Quand je demande d'appliquer, de lister ou de reprendre les leçons notées : lire `~/.claude/lessons-pending.md`, champs repérés par leurs étiquettes (`Choix :`, `Preuve :`), pas par leur position. Lister : une ligne par leçon, avec son `Choix` s'il y en a un, sans rien écrire. Appliquer : reprendre chaque leçon à l'étape 2, une à la fois (une règle a pu être écrite entre-temps), puis refaire l'étape 4 en entier : une forme ou une force écrite hors de `Choix` est un indice, pas un résultat ; si le calcul donne autre chose que la note, le dire en une ligne. Un `Choix` qui donne une forme se suit : pas de question 1, la question 2 directe avec cette forme. Une attente ou un refus écrit (« attendre », « si le cas revient », « ne pas faire ») se respecte : cite la leçon en une ligne avec sa décision et demande seulement si je la lève ; sinon elle reste. Sortent du fichier, avec Edit : une leçon écrite (ligne d'un `CLAUDE.md` ou d'une rule) ou refusée. Une leçon déjà présente : dis en une ligne où elle est écrite, et ne la retire qu'après mon oui. Un hook ou un skill à construire y reste jusqu'à ce que je dise que c'est fait, comme une leçon que je repousse. Fichier absent ou vide : le dire en une ligne.

## Exemples
| Leçon | Forme et endroit | Force | Les deux regards |
|---|---|---|---|
| « Utilise des mots simples » | ligne, `CLAUDE.md` perso | obligation | d'accord : sert à chaque session, et aucun script ne juge si des mots sont simples |
| « Ne lance pas de formateur : le commit s'en charge » (Red Lab) | hook qui bloque `prettier --write`, ou ligne du `CLAUDE.md` du projet | obligation | désaccord : la grille dit une ligne (sert à chaque session du projet), la forme la moins chère est un hook (un script voit la commande) ; proposer les deux, avec la raison de l'ordre |
| « Quand un skill du catalogue change, écrire son CHANGELOG » | hook de mon profil | obligation | d'accord : un moment précis, et un script voit le fichier changé sans son CHANGELOG |
| « Pour expliquer un plan complexe, cacher d'abord ce qui complique » (ma note sur la méthode des jeux) | ligne, `CLAUDE.md` perso | piste | une piste reste une ligne de texte |

## Erreurs fréquentes
| Erreur | Correction |
|---|---|
| Une piste écrite comme une règle, ou une règle écrite comme une piste | Une correction de comportement ou une demande de forme est une règle, même sans « toujours » ou « jamais » ; un goût ou une idée reste une piste |
| Une règle écrite sur l'élément corrigé (un seul objet, un seul endroit) | Écrire le principe qui vaut pour tous les éléments du même genre ; l'élément corrigé va dans la preuve |
| Écrire la leçon parce que ma réponse libre commence par « oui », alors qu'elle contient une remarque | Dire ce que j'ai compris, réécrire avec la remarque, reposer la même question ; écrire seulement après mon accord sur le nouveau texte |
