# thinking

Des skills pour prendre du recul avant de décider. Ils servent à mettre à plat un sujet encore flou, à discuter une idée au lieu de l'accepter, à faire juger une décision, à repérer des biais, à chercher la vraie cause d'un problème qui résiste et à chercher des idées ailleurs que dans la conversation.

## En clair : ce qu'il t'apporte

**État** : utilisable, à améliorer. Certains de ses skills ont beaucoup servi, d'autres jamais.

| Skill | En clair | Se lance |
|---|---|---|
| `think-through` | Mettre à plat une idée ou un besoin flou : le besoin réel, les options, les risques, ce qui reste à décider. | Tout seul |
| `challenge` | Discuter ton idée au lieu de la prendre telle quelle : ce qu'elle règle, ce qu'elle laisse, ce qui existe d'autre. | Tout seul |
| `diagnose` | Après deux essais ratés sur un même problème, arrêter de retoucher et chercher la vraie cause. | Tout seul |
| `scout` | Chercher sur internet ce que d'autres ont fait : autres métiers, recherche, retours d'échec, solution la plus simple. | À la demande |
| `council` | Faire juger une décision lourde par cinq écoles de pensée (Popper, pragmatisme, stoïcisme, dialectique, doute méthodique). | À la demande |
| `biases` | Repérer les biais dans un texte : une proposition, un plan, ou une réponse de Claude. | À la demande |

**Pour qui, et quand.**
- **Chef de projet** : cadrer un projet ou un lot avant de le lancer ; peser deux organisations possibles ; vérifier un plan avant de le présenter.
- **Fonctionnel ou analyste** : transformer une demande d'une ligne en besoin clair ; vérifier qu'une spécification ne répond pas à côté.
- **Direction** : faire examiner une décision difficile à défaire ; demander « quels biais tu vois dans ce plan ? ».
- **Commercial ou autre métier** : préparer une proposition et la faire contredire avant le client ; chercher comment d'autres secteurs traitent un problème.

**Ce qu'il apporte.**
- Des décisions mieux argumentées : chaque option est jugée sur les mêmes critères, avec ses limites.
- Moins de temps perdu à retoucher une mauvaise piste.
- Des idées venues de l'extérieur, pas seulement de la conversation.
- Une recommandation franche de Claude, marquée comme la sienne : la décision reste la tienne.

**Ce qu'on peut en attendre.**
- `think-through`, `challenge` et `scout` ont servi à trancher de vraies décisions du catalogue ; `challenge` s'était lancé 41 fois sur le poste où le catalogue est construit (compté le 28/11/2026).
- `diagnose`, `council` et `biases` n'avaient pas été lancés en vraie séance fin novembre 2026.
- Les cinq écoles de `council` sont jouées par le même modèle : leur accord ne prouve pas que la décision est bonne. Il coûte environ 0,50 $ par décision.
- `scout` lance plusieurs recherches en parallèle ; une page payante n'est pas lue.

**Cas réel (novembre 2026), `diagnose`.** Sur un projet d'outils de bureau, un effet visuel résistait aux correctifs successifs. Claude retouchait toujours la même piste. La vraie cause n'est apparue qu'en élargissant la recherche, et la meilleure solution est venue d'en dehors de la piste suivie. Ce cas a fait naître `diagnose`.

**Cas réel (novembre 2026), `challenge`.** Une animation a demandé une douzaine d'essais, parce que Claude avait repris une idée sans la discuter. C'est l'origine de `challenge`, qui a ensuite servi à trancher plusieurs décisions du catalogue.

**Cas réel (novembre et décembre 2026), `scout`.** La question : comment fiabiliser des dizaines de petits programmes lancés par des assistants. La recherche a passé en revue 35 approches. Conclusion, décidée après lecture : garder l'existant et abandonner le chantier. Rien n'a été construit ; la recherche a évité des jours de travail inutile.

**Cas réel (novembre 2026), `think-through`.** La vérification de l'organisation du catalogue a été menée avec ce skill, puis avec `challenge`. Elle a conduit à garder un seul catalogue plutôt que deux (un pour l'équipe, un personnel).

**Exemple, analyste.** Une demande arrive : « il faudrait un tableau de bord pour le service client ». L'analyste écrit à Claude « on creuse ça ensemble ? ». Claude demande à qui sert le tableau, quelle décision il doit aider à prendre et ce qui existe déjà. Il propose deux ou trois pistes avec leurs risques, puis un dossier court : le besoin, le choix retenu, ce qui reste à décider.

**Exemple, commercial.** « Je pense qu'on devrait offrir 20 % de remise pour signer avant la fin du trimestre. » Claude reformule l'idée dans sa meilleure version. Il dit ce qu'elle règle (signer vite), ce qu'elle laisse (la marge, le précédent pour les autres clients) et d'autres approches (un paiement échelonné, un service offert). Il donne sa recommandation, et le commercial choisit.

## Pourquoi ce plugin existe

- **Dire oui trop vite.** Quand l'utilisateur propose une idée, le risque est que Claude la prenne telle quelle et la note comme décidée. Personne ne regarde ce qu'elle laisse de côté ni s'il existe mieux.
- **Se relire soi-même.** Celui qui a écrit une proposition voit mal ses propres défauts. Plusieurs skills confient donc la lecture à un sous-agent qui n'a pas la conversation sous les yeux.
- **Retoucher sans fin.** Après deux correctifs ratés, un troisième sur la même piste a peu de chances de marcher.
- **Tourner en rond entre nous.** Les options comparées viennent souvent toutes de Claude ou de l'utilisateur. Ce que d'autres ont déjà essayé, ailleurs, n'est jamais regardé.

## Comment s'en servir

Il n'y a rien à lancer à la main. Chaque skill se lance quand la demande correspond, en mots ordinaires (exemples plus bas).

- `think-through`, `challenge` et `diagnose` se lancent d'eux-mêmes dès que la situation se présente.
- `biases`, `council` et `scout` se lancent seulement à la demande de l'utilisateur, ou quand Claude les a proposés et que l'utilisateur a dit oui. Ils lancent des sous-agents, qui coûtent.

Aucun skill ne tranche : c'est toujours l'utilisateur qui décide.

## Comment il marche

### `challenge` : discuter une idée avant de la retenir

**Quand il se lance.** Dès que l'utilisateur donne son idée ou son choix au lieu de prendre ce que Claude propose, même en une phrase : « et si on mettait tout dans un seul fichier ? », « pq pas un cache ? », « t'es sûr que c'est mieux que X ? », une réponse « Autre » qui propose une solution, ou « il faut surtout repenser la solution ».

**Quand il ne se lance pas.** Quand l'utilisateur choisit une option que Claude avait proposée, pour un simple détail ou une question de fait. Pour chercher ce que font les autres, c'est `scout`.

**Ce qu'il fait.** Claude trie d'abord : l'idée change-t-elle la suite, et Claude y voit-il une limite ? Pour un petit enjeu, une ligne suffit (« Attention à X ; on garde quand même ? »). Sinon, Claude redit l'idée dans sa meilleure version, puis dit en un seul message ce qu'elle règle, ce qu'elle laisse, ses limites avec leur raison, toutes les autres approches qu'il trouve (sans internet), et sa recommandation franche. Si l'utilisateur répète son idée, Claude change d'avis sur une nouvelle preuve, mais pas sur le même argument dit autrement. Pour une décision lourde, il propose `scout`, sans le lancer.

**Ce qu'il rend.** Une seule question à la fin, avec les options numérotées et « (Recommandé) » sur la meilleure. Une fois d'accord, une ligne « Décidé : … / Limite acceptée : … ». Rien n'est écrit dans un fichier avant l'accord.

### `council` : faire juger une décision par plusieurs écoles

**Quand il se lance.** Quand l'utilisateur le demande : « fais juger ça par plusieurs écoles », « la conférence des philosophes », « qu'en dirait Popper ? », ou quand il dit oui à la proposition de Claude pour une décision lourde (difficile à défaire, qui touche plusieurs personnes ou beaucoup de travail).

**Quand il ne se lance pas.** Pour un choix sans enjeu, pour discuter une idée (c'est `challenge`) ou pour une question de culture sur une école.

**Ce qu'il fait.** Claude écrit le dossier de la décision : la proposition avec les mots de l'utilisateur et les faits qui la concernent, sans son propre avis. Un seul sous-agent, sans la conversation, prend tour à tour le point de vue de chaque école. Il y en a cinq, une par fichier dans `references/` : Popper, pragmatisme, stoïcisme, dialectique, doute méthodique. Par défaut les cinq ; si l'utilisateur en nomme, seulement celles-là.

**Ce qu'il rend.** La réponse du sous-agent en entier : une partie par école avec ses raisons, puis ce sur quoi les écoles s'accordent, ce sur quoi elles ne s'accordent pas et ce qui ferait trancher. Dessous, le dossier exact donné au sous-agent. Pas de décision.

Coût mesuré dans les tests du skill : environ 0,5 $ par décision.

### `biases` : repérer les biais dans un texte

**Quand il se lance.** Quand l'utilisateur demande si un texte est biaisé : une proposition, un plan, un de ses messages ou une réponse de Claude. Par exemple : « quels biais tu vois ? », « ta réponse est complaisante ? », « tu dis oui pour me faire plaisir ? », « j'ai raisonné trop vite ? ».

**Quand il ne se lance pas.** Pour la définition d'un biais, un biais statistique (échantillon, modèle de classification), relire du code, ou discuter une idée (c'est `challenge`).

**Ce qu'il fait.** Un sous-agent sans le contexte de la séance lit le texte. Il s'appuie sur une liste courte de 13 biais (9 humains, 4 propres aux modèles de langage, avec sources). Si l'utilisateur demande « à fond » ou « tous les biais », il lit aussi un catalogue plus long, dont la solidité n'est pas vérifiée.

**Ce qu'il rend.** Pour chaque biais : son nom et son sens, la phrase du texte qui le montre, pourquoi c'est un « signe possible », la correction proposée. On parle du texte, pas de la personne. « Aucun biais clair » est une réponse possible. Rien n'est écrit dans un fichier.

### `diagnose` : chercher la vraie cause d'un problème qui résiste

**Quand il se lance.** Quand un problème technique a déjà résisté à des essais : deux correctifs ratés, un essai raté suivi de « trouve la vraie cause », « tjrs pas d'effet », ou une mesure de Claude qui dit le contraire de ce que voit l'utilisateur.

**Quand il ne se lance pas.** Pour une première panne, sans essai raté. Pour une idée à discuter, c'est `challenge`. Pour un reproche sur la façon de travailler, c'est la commande `/skills:stuck` du plugin `skills`.

**Ce qu'il fait.** Claude arrête les retouches. Il sépare ce qui est mesuré de ce qui est supposé. Il écrit au moins trois autres approches que « retoucher ce qu'on retouche », dont une nouvelle. Puis il prépare un test qui retire ou remplace l'élément suspect, écrit avant de le lancer ce que chaque résultat voudrait dire, le lance lui-même, observe le résultat et remet l'état d'avant.

**Ce qu'il rend.** La cause avec sa preuve. Si plusieurs pistes restent : la liste classée, avec ce que le test a écarté et le coût de chacune, puis une seule question.

### `scout` : chercher des approches ailleurs

**Quand il se lance.** Quand l'utilisateur veut voir ce que d'autres ont trouvé : « cherche ailleurs », « des alternatives », « un état de l'art », « comment d'autres métiers gèrent ça ? », « on ne parle qu'entre nous ». Claude peut aussi le proposer, sans le lancer, quand toutes les options viennent de la conversation, une seule fois par chantier.

**Quand il ne se lance pas.** Pour une question de fait, la doc d'un outil précis, un bug qui résiste (c'est `diagnose`) ou une idée à discuter (c'est `challenge`).

**Ce qu'il fait.**
1. Claude écrit le problème en mots généraux, sans les solutions déjà discutées, et garde à part ce qui est déjà décidé.
2. Il choisit des angles de recherche, sans plafond. Deux sont toujours là : « la solution la plus simple connue, y compris ne rien faire » et « retours d'échec ». D'autres : articles de recherche, autres métiers, outils qui le font déjà, normes.
3. Il montre le problème, les angles et le dossier des notes, puis attend le oui de l'utilisateur, même quand c'est lui qui a demandé la recherche.
4. Un sous-agent par angle cherche sur internet (environ 15 appels chacun) et écrit ses notes dans un fichier.
5. Pour les pages refusées, les tests anti-robot et les PDF illisibles, Claude passe par le script `scripts/browser.mjs` (voir plus bas). S'il reste des sources bloquées, il demande à l'utilisateur de les débloquer ou de les enregistrer, et attend. Les articles payants ne sont pas ouverts.
6. Un dernier sous-agent écrit le compte rendu à partir des notes.

**Ce qu'il rend.** Un fichier `compte-rendu.md` long et détaillé, dans un dossier `docs/recherche-<sujet>-<date>/` (ou un autre dossier proposé si le projet n'a pas de `docs/`). Il garde toutes les approches avec leurs sources, les compare à ce qui est déjà décidé et dit ce qui ferait trancher. Dans le chat : un résumé, les sources restées bloquées, le nombre de sous-agents lancés, et la recommandation de Claude, marquée comme la sienne.

Le coût n'a pas été mesuré : plusieurs sous-agents cherchent sur internet.

### `think-through` : mettre un sujet à plat avant de construire

**Quand il se lance.** Quand l'utilisateur a une idée, un besoin ou un point encore flou et veut le mettre à plat : « on creuse ça ensemble ? », « on remet tout à plat », « je ne sais pas trop ce que ça doit contenir ». Tout type de projet, au début comme en cours de route.

**Quand il ne se lance pas.** Pour un ticket déjà précis, pour comparer deux options connues, pour discuter une idée (c'est `challenge`) ou chercher ce que font les autres (c'est `scout`).

**Ce qu'il fait.** Claude écoute l'idée, puis comprend le besoin. Il règle ensuite la profondeur d'après ce qui est en jeu (petit, moyen ou grand) et le dit avec sa raison. Selon la taille, il passe par tout ou partie des sept étapes : entendre l'idée, comprendre le besoin, explorer des options, chercher les risques, trancher, fixer les limites, écrire le dossier. Les questions arrivent une à une ou par trois au plus, chacune avec une réponse par défaut.

**Ce qu'il rend.** Pour un petit sujet, quelques lignes. Sinon un dossier court : le besoin, le choix retenu, les limites, les risques et ce qui reste à décider. Claude ne décide rien à la place de l'utilisateur.

#### `scripts/browser.mjs` : ouvrir une page dans une vraie fenêtre

Le script ouvre une fenêtre Chromium ou Chrome visible, pour que l'utilisateur puisse passer à la main un test anti-robot ou une page refusée. Ensuite il lit la page. Il a quatre commandes : `open`, `read` (écrit le texte de la page dans un fichier), `download` (enregistre un fichier, un PDF par exemple, avec les cookies de la fenêtre) et `close`. La fenêtre et son profil restent après la fin du script : un test passé sert pour les pages suivantes.

Sous Linux, la fenêtre est lancée avec la classe `claude-bg` (`--class=claude-bg`). La classe ne cache rien par elle-même : c'est une règle de fenêtre du bureau qui s'en sert. Exemple KDE Plasma : règle sur la classe de fenêtre `claude-bg`, « Réduit : appliquer au démarrage ». Sans règle, la fenêtre s'ouvre devant le travail de la personne. Sur Mac et Windows, l'option n'est pas passée.

Il a besoin de :
- Node 22 ou plus ;
- Chromium ou Chrome installé (ou la variable `CHROME_PATH`) ;
- `pdftotext` pour lire les PDF téléchargés (les sous-agents de recherche utilisent aussi `curl`) ;
- la copie `_shared/` des modules communs, livrée avec le plugin à côté du script (`contract/` et `browser/`) : rien à régler ; si elle manque, mettre le plugin à jour (`claude plugin update thinking@redlab-toolbox`).

Sans Node ou sans navigateur, Claude donne les adresses à l'utilisateur pour qu'il les ouvre et les enregistre lui-même.

## Limites

- `council` : les écoles sont toutes jouées par le même modèle. Leur accord ne prouve pas que la décision est bonne.
- `biases` : seule la liste courte a des sources vérifiées ; le catalogue long sert de renfort, sans vérification.
- `scout` : le coût n'est pas mesuré, et une page payante reste non lue.
