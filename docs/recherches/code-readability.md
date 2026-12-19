# Lisibilité du code écrit avec un assistant IA : consignes, contrôles, relecture

## Question

19/12/2026, GF-86. Comment faire que le code de l'équipe (Java, C#, Python, TypeScript) se comprenne à la première lecture par quelqu'un qui ne l'a pas écrit, quand une grande partie de ce code est écrite par un assistant de code IA ? Et comment vérifier que l'assistant suit cette exigence ?

Pourquoi : Gabriel demande une « règle d'or » de lisibilité, outillée dans Claude Code : « que le code parle pour nous », « comme un bon livre », « quitte à perdre de l'optimisation avec un peu plus de variables, ou faire une fonction qui wrap une déjà existante ». Elle doit être « solide pour toutes les technos » et s'inspirer de Ponytail et d'autres dépôts connus.

Méthode : une recherche `scout` en deux tours, sur 9 angles (consignes publiques pour assistants, Ponytail, contrôles automatiques par langage, mesures de la lisibilité, suivi d'une consigne par un assistant, guides de style officiels, critiques des façons habituelles, solution la plus simple, retours d'échec). Elle a relevé 78 approches en 9 familles. Le compte rendu était dans un dossier temporaire : ce qui sert est recopié ici.

## Réponse (pistes, aucune n'est une décision)

### 1. Une consigne écrite ne suffit pas : il faut aussi un contrôle qui ne dépend pas de l'IA

- **La doc de Claude Code le dit elle-même** : « If something has to happen every time, make it a hook, a deny rule, or a managed setting. CLAUDE.md is for guidelines, and Claude is allowed to decide a guideline doesn't apply. » Elle conseille un hook `PostToolUse` sur `Edit|Write` pour lancer le formateur, et de garder peu de hooks, car chacun finit par se déclencher à tort.
- **Un skill seul ne se lance pas toujours.** JetBrains a copié le `SKILL.md` de Ponytail seul : il ne s'est activé aucune fois sur 10 séances (« Not rarely. Never »). Dans Ponytail, c'est un hook de démarrage qui injecte la règle.
- **Une consigne s'use au fil de la séance.** McMillan mesure environ 5,6 % de chances de conformité en moins par fonction écrite en plus dans une séance (1 650 séances, TypeScript, un seul auteur, règle triviale).
- **Chaque règle est assez bien suivie, toutes ensemble rarement.** OctoBench : chaque contrôle est respecté dans 79,75 % à 85,64 % des cas selon le modèle, mais une tâche entièrement conforme n'arrive que dans 9,66 % à 28,11 % des cas.
- **Un fichier de consignes coûte.** AGENTbench : un fichier d'instructions n'améliore pas en général la réussite des tâches et coûte plus de 20 % de calcul en plus (mesure de réussite, pas de style).
- **Les sous-agents reçoivent les mêmes consignes.** Un sous-agent sur mesure charge les `CLAUDE.md` de la séance principale, et un fichier importé par `@chemin` se charge avec le `CLAUDE.md` qui l'importe (doc de Claude Code, pages *Sub-agents* et *Memory*, lues le 19/12/2026).

### 2. Une consigne de lisibilité peut ne rien changer, sans que ça se voie

- **Harness-IF** ne compte que les règles qui contredisent ce que l'IA fait déjà : une règle qui demande le comportement par défaut ne prouve rien. Or la lisibilité est déjà ce que l'IA vise (`DÉDUIT` par les chercheurs) : une consigne de lisibilité peut donc ne rien changer.
- **La forme de la phrase compte un peu.** Sur une règle triviale (un commentaire marqueur), la forme « fais X » est suivie à 78,0 % sur Opus, la forme « si… alors » à 64,2 % ; la forme « ne pas » fait moins bien sur 2 combinaisons sur 4 ; ajouter une raison ne change rien (arXiv 2611.04367, préimpression).
- **Seul un essai avec et sans la règle le dirait.** Méthode de JetBrains : mêmes tâches, deux bras, médiane, test des signes. À 10 tâches le verdict était flou, à 80 il était stable. Aucun banc d'essai lu ne mesure la lisibilité.

### 3. Les linters : utiles pour le mécanique, aveugles au sens des noms

Seuils par défaut quand la règle est activée, lus dans la doc officielle ou le code source de l'outil :

| Langage | Complexité | Taille, paramètres | Noms |
|---|---|---|---|
| Java | Sonar S3776 (complexité cognitive) : 15 « pour la plupart des langages » (forum Sonar ; valeur Java non lue à part). Checkstyle `NPathComplexity` : 200 | Checkstyle `MethodLength` : 150 lignes ; `ParameterNumber` : 7 | Checkstyle `AbbreviationAsWordInName` |
| C# | Roslyn CA1502 (cyclomatique) : 25 ; CA1505 (maintenabilité) : sous 10. Les deux sont coupées par défaut, même avec `AnalysisMode` `All`. Sonar S3776 : valeur non lue | Aucune règle de longueur ni de nombre de paramètres trouvée dans les analyseurs .NET lus | `IDE1006` par `.editorconfig` ; en CI, il faut `EnforceCodeStyleInBuild=true` |
| Python | Sonar S3776 : 15 (code source). Ruff `C901` : 10 | Pylint : `max-args` 5, `max-branches` 12, `max-locals` 15, `max-statements` 50, `max-returns` 6, `max-nested-blocks` 5 | Pylint `invalid-name` (C0103), Ruff famille `N` |
| TypeScript | Sonar S3776 : 15 (code source). ESLint `complexity` : 20 | ESLint : `max-depth` 4, `max-params` 3, `max-lines-per-function` 50 | `@typescript-eslint/naming-convention`, `id-length`, `unicorn/prevent-abbreviations` |

- **Les linters ne voient qu'une petite partie du problème.** Sur 2 401 commentaires de revue de 363 projets Java, 42 % portent sur la compréhension du code ; SpotBugs, PMD, SonarQube et Checkstyle réunis en couvrent moins de 30 % (arXiv 2410.21990, préimpression).
- **Aucun contrôle trouvé ne vérifie qu'un nom est juste ou clair** : `data2` passe partout. Un LLM juge, lui, est très sensible aux noms : remplacer les noms de 12 classes Java par des noms absurdes fait chuter sa note jusqu'à -78,9 %, alors que SonarQube ne change pas la sienne (arXiv 2507.05289).
- **Les seuils ne reposent sur aucune étude.** Ils varient d'un outil à l'autre (cyclomatique 10, 20 ou 25 ; paramètres 3, 5 ou 7). Le livre blanc de la complexité cognitive ne cite aucune étude ; une méta-analyse trouve un lien avec le temps de compréhension, mais des résultats mitigés sur la justesse de cette compréhension.
- **Un agent peut faire taire le linter au lieu de corriger.** D'où la règle `no-type-suppression` de `byor`, et `ban-ts-comment` ou `reportUnusedDisableDirectives` chez Steve Kinney (JS/TS), qui prévient aussi que découper une fonction pour passer sous la limite peut cacher la logique.
- **Introduire un linter sans braquer l'équipe.** Test Double : une PR minimale et réversible (configuration plus un fichier des écarts existants, sans toucher au code), viser le consensus ; tout corriger d'un coup (environ 13 000 erreurs) a échoué. Ben Nadel a abandonné un linter de style au bout de 3 mois, mais garde l'analyse statique utile (variable inutilisée, code mort).
- **Un linter pensé pour le code d'agent existe** : agent-slop-lint (25 règles, dont quelques-unes sur les noms, pour Python, JavaScript, TypeScript, Go, Java et C#). Un seul auteur, aucune mesure d'efficacité.

### 4. La relecture par un autre membre reste le seul vrai test

- **Chez Google, la revue de code a été introduite pour la lisibilité** et la maintenabilité, pas d'abord pour trouver des défauts. Médiane : 1 relecteur, 24 lignes modifiées (Sadowski et al., ICSE 2018). Le modèle repose sur la propriété du code et une certification de lisibilité, absentes d'une équipe de 3.
- **Aucune mesure ne prédit la compréhension.** Scalabrino et al. : « none of the investigated metrics show a significant correlation with the snippets' understandability » (121 métriques, 63 développeurs). Lisibilité perçue et compréhension réelle sont deux choses différentes.
- **L'expérience du lecteur pèse plus que le code** (Chin et Holmes, ICPC 2026). Le relecteur a environ dix fois moins de temps que l'auteur (Rocklin). Le manque de temps est l'obstacle cité par 79 % des praticiens interrogés par Atlassian.
- **Une revue par IA complète, sans remplacer.** La doc de Claude Code demande de garder « skip style » dans la consigne d'un relecteur IA : « A reviewer that's asked to find problems will always find something. »

### 5. Noms, variables intermédiaires, commentaires

- **Des mots plutôt que des abréviations** : compréhension 19 % plus rapide chez 72 développeurs C# professionnels (Hofmeister et al., 2017). Chez 100 étudiants et novices, pas de différence mesurée (Scanniello et al., 2017).
- **Le nom compte plus que la structure** : des variables intermédiaires bien nommées aident un peu, des noms vides (`tmp1`) nuisent un peu (Cates et al., ICPC 2021, 113 participants, fonctions mathématiques courtes).
- **Commentaires : le pourquoi, pas le quoi.** Tous les guides lus convergent : PEP 8 (« Comments that contradict the code are worse than no comments »), Google Python (« never describe the code »). Nuance : Ousterhout défend les commentaires d'interface.
- **Les guides officiels placent le lecteur en premier** : Google (« optimize for the reader of the code rather than the author »), Google Python (« Optimize for readability, not conciseness »), Google TypeScript (« A little bit of repetition or verbosity is often much cheaper than the long term cost of complex type expressions »). Les conventions .NET précisent qu'elles viennent du runtime, qui a des contraintes de performance sur ses chemins critiques que beaucoup d'applications n'ont pas.

### 6. Fonctions qui en enveloppent une autre : les sources se contredisent

- **Pour, à conditions** : Fowler (le critère est l'écart entre l'intention et la mise en œuvre, pas la longueur) ; Normand (garder une fonction d'une ligne quand son nom ajoute un sens métier, quand elle sert à plusieurs endroits ou quand elle n'est pas évidente) ; Carlo (« A function that just calls another is not bad design by itself ») ; Leman (« When the code you extract is more readable than the function name you replace it with, you've gone too far »).
- **Contre** : Ousterhout (une méthode qui ne fait que transmettre est un signal d'alerte, sauf si la couche ajoute un sens) ; Rocklin (l'auteur sent le bénéfice, le relecteur paie le coût) ; Vaillant ; Ponytail (« No abstraction, wrapper… nobody asked for ») ; la règle `no-routing-functions` de `byor`.
- **Le seul accord des deux camps** : une fonction d'une ou deux lignes qui isole un appel réseau, base ou file de messages, pour le remplacer dans un test.
- **Une seule mesure directe** : chez 32 novices Java, extraire une fonction réduit le temps jusqu'à 78,8 % sur une tâche difficile, mais l'augmente de 166,9 % sur une tâche simple (da Costa et al., préimpression).
- **Le code d'IA pèche plutôt par l'excès inverse** : les LLM écrivent plus de méthodes trop longues que les humains et extraient peu d'aides (Zhu, Tsantalis, Rigby, préimpression).
- **Aucune source ne tranche** le cas d'une fonction qui ne sert qu'à nommer l'intention.

### 7. Ponytail

- **Ce qu'il fait** : il fait écrire moins de code neuf. Il suit une échelle en 6 barreaux (l'élément existe-t-il, déjà dans le code, bibliothèque standard, dépendance installée, une ligne lisible d'un coup d'œil, sinon le code minimal) et ne retire jamais la validation aux frontières, la gestion d'erreur qui évite une perte de données, la sécurité ni l'accessibilité. Seul passage sur le lecteur : « A one-liner that needs decoding is not short. » Aucune règle sur les noms ni les variables intermédiaires.
- **Ce qu'en mesure JetBrains** (80 tâches appariées) : -54 % de code annoncés, -15,4 % mesurés (p = 0,088) ; coût -10,3 % ; qualité sans différence détectée. Un seul commentaire `shortcut:` sur 80 essais : « the ladder gets followed; the paperwork does not ».
- **Ce qu'il laisse** : son but (écrire moins) n'est pas la lisibilité, et il est opposé aux fonctions qui en enveloppent une autre. Son échelle et ses « jamais coupés » existent déjà dans le skill `code:standards` du dépôt.

### 8. Lisibilité contre performance

- Appuis : Google, les conventions .NET (contraintes du runtime, pas d'une application) et les praticiens lus conseillent d'écrire clair et de mesurer avant d'optimiser.
- Contre : Muratori mesure, de façon approximative, un code environ 10 fois plus rapide sans polymorphisme, en C++ ; il ne mesure pas la lisibilité. Sans objet pour des services dominés par les entrées-sorties (`DÉDUIT`, non vérifié).
- Le coût en performance d'une règle de lisibilité dans les services du POC : `INCONNU`, aucune source.

## Sources

Consignes et outils pour assistants :
- Doc de Claude Code : https://code.claude.com/docs/en/best-practices (extraits lus) ; https://code.claude.com/docs/en/sub-agents et https://code.claude.com/docs/en/memory (lus le 19/12/2026, via Context7). La page sur les hooks n'a pas été lue.
- Ponytail : https://github.com/DietrichGebert/ponytail (`SKILL.md`, `AGENTS.md`, `INSTALL.md` lus).
- JetBrains, essai de Ponytail (28/07/2026) : https://blog.jetbrains.com/ai/2026/07/ponytail-skill-claude-tested/ (lu en entier).
- `byor` : https://pypi.org/project/byor/ ; Steve Kinney : https://stevekinney.com/courses/agentic-engineering-playbook/lint-rules-for-agent-edited-code ; agent-slop-lint : https://github.com/JordanGunn/agent-slop-lint.

Suivi d'une consigne par un assistant :
- OctoBench : https://arxiv.org/abs/2601.10343 ; Harness-IF : https://arxiv.org/abs/2608.11727 ; formulation des règles : https://arxiv.org/abs/2611.04367 ; McMillan : https://arxiv.org/abs/2605.10039 ; AGENTbench : https://arxiv.org/abs/2602.11988 (résumé seulement) ; RACE : https://arxiv.org/pdf/2407.11470.

Contrôles automatiques :
- Sonar S3776 : https://community.sonarsource.com/t/s3776-reason-for-the-current-default-value-of-15/127103 ; livre blanc : https://www.sonarsource.com/docs/CognitiveComplexity.pdf.
- Checkstyle : https://checkstyle.org/checks/metrics/npathcomplexity.html, https://checkstyle.org/google-style.html.
- Roslyn : https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca1502 ; https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview.
- Pylint : https://pylint.readthedocs.io/en/stable/user_guide/configuration/all-options.html ; Ruff : https://docs.astral.sh/ruff/settings/ ; ESLint : https://eslint.org/docs/latest/rules/complexity.
- Commentaires de revue Java : https://arxiv.org/pdf/2410.21990 ; LLM juge : https://arxiv.org/pdf/2507.05289.
- Test Double : https://testdouble.com/insights/implementing-rubocop-consensus-building ; Ben Nadel : https://www.bennadel.com/blog/3312-after-3-months-of-javascript-linting-its-pretty-much-all-pain-and-no-gain.htm.

Relecture et mesure de la lisibilité :
- Sadowski et al., ICSE 2018 : https://sback.it/publications/icse2018seip.pdf ; Google, *Software Engineering at Google*, ch. 8 : https://abseil.io/resources/swe-book/html/ch08.html.
- Scalabrino et al. : https://www.cs.wm.edu/~denys/pubs/TSE'19-Understandability.pdf ; Chin et Holmes : https://www.cs.ubc.ca/~rtholmes/papers/icpc_2026_chin.pdf (extrait) ; Atlassian : https://arxiv.org/html/2501.11264v3.

Façons d'écrire :
- Hofmeister et al. : https://www.se.cs.uni-saarland.de/publications/docs/HoSeHo17.pdf ; Cates et al. : https://arxiv.org/pdf/2103.11008.
- Fowler : https://www.martinfowler.com/bliki/FunctionLength.html ; Leman : https://medium.com/codex/should-functions-be-small-e76b45aa93f ; Carlo : https://understandlegacycode.com/blog/are-wrapper-functions-bad-design ; Normand : https://ericnormand.substack.com/p/zillions-of-one-line-functions ; Rocklin : https://matthewrocklin.com/avoid-indirection/ ; Ousterhout : https://github.com/johnousterhout/aposd-vs-clean-code ; Vaillant : https://loup-vaillant.fr/articles/source-of-readability.
- da Costa et al. : https://arxiv.org/abs/2602.18579 ; Zhu, Tsantalis, Rigby : https://arxiv.org/html/2605.02741v1.
- Guides : https://google.github.io/styleguide/pyguide.html ; https://google.github.io/styleguide/tsguide.html ; https://google.github.io/styleguide/javaguide.html ; https://peps.python.org/pep-0008/ ; https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions.
- Muratori : https://www.computerenhance.com/p/clean-code-horrible-performance.

## Limites

- **Beaucoup de préimpressions**, dont plusieurs d'un seul auteur (McMillan) ou d'auteurs liés à un éditeur d'outils (CodeScene). Les études sur le suivi d'une consigne (formulation, McMillan, RACE) testent une règle triviale (un commentaire marqueur, une casse, une longueur) : leurs taux ne se transposent pas à « se lit bien ».
- **Mesures indirectes** : lignes et coût (Ponytail), indices de maintenabilité ou de complexité, avis déclarés. Les études sur les noms et l'extraction portent sur des étudiants ou des novices, des tâches courtes, souvent un seul langage.
- **Seuils non lus** : Sonar S3776 pour Java et C# ; ESLint `max-lines` et `max-statements` ; Checkstyle `CyclomaticComplexity` ; l'état par défaut des familles `N`, `D`, `PL` et `C90` de Ruff. Que S3776 soit actif dans la configuration Sonar du projet : `NON VÉRIFIÉ`.
- **Lu seulement par extrait ou par résumé** : AGENTbench, da Costa (texte complet non lu), Carlo, Normand, Rocklin, Ousterhout (fiches secondaires, livre non lu), la page des hooks de Claude Code. Les commandes de relecture de Ponytail (`/ponytail-review` et les autres) n'ont pas été lues.
- **Rien trouvé** : une étude qui mesure si un assistant suit une consigne de lisibilité en Java, C#, Python ou TypeScript ; un retour d'usage d'une équipe de 3 avec un assistant IA ; un contrôle automatique du sens d'un nom sans IA ; des conventions de lisibilité propres à Spring Boot, ASP.NET Core, Django ou React.
- **Sources bloquées** : un banc d'essai tiers de Ponytail (page en 404, sans archive) ; le billet InVision sur ESLint (domaine disparu) ; la fiche Sonar de S3776 pour C#. Laissés de côté : le rapport complet de GitClear (derrière un formulaire) et la norme ISO/IEC 25010 (payante).

## Pourra resservir pour

- **GF-86, la règle d'or de lisibilité** : le fichier `lisibilite.md` du plugin `code` (chargé par le `CLAUDE.md` du projet), la question de relecture du modèle de PR, le point « Lisibilité » de l'agent `change-reviewer`, et la phrase sur les suppressions de lint de `.claude/rules/evidence-and-checks.md`.
- **Les linters de chaque langage en CI**, puis un hook de lint après édition, quand les modules auront du code : le tableau des seuils de la partie 3, et la façon de les introduire sans braquer l'équipe.
- **Un essai avec et sans la règle**, si les relectures trouvent le code écrit par l'IA difficile à lire malgré elle : la méthode de JetBrains (partie 2).
