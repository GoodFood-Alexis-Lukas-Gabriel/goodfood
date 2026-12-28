# Analyse de qualité gratuite avec gate bloquante

## Question

Le 14/12/2026, pour GF-74 : peut-on avoir Sonar gratuitement, hors essai limité dans le temps ? Sinon, quel outil gratuit donne une quality gate bloquante dans GitHub Actions ? Le dépôt est privé, dans une organisation GitHub, et les PR visent `dev`, pas `main`. Le monorepo aura du Java, du C#, du Python et du JS/TS.

## Réponse

- **SonarQube Cloud a une offre Free, sans limite de durée** : dépôts privés jusqu'à 50 000 lignes, 5 membres au plus, gate « Sonar way » imposée (pas de gate personnalisée). Elle n'analyse que la branche principale. Une PR n'est analysée que si elle vise la branche principale : nos PR vers `dev` ne le seraient donc pas.
- **Dépôt public** : l'offre Free OSS lève la limite de lignes et de membres et analyse les branches de fonctionnalité. Elle demande une licence open source.
- **Programme éducation Sonar** : aucun trouvé, en dehors d'une bourse réservée aux universités et aux instituts de recherche.
- **SonarQube Community Build** (gratuit, à héberger soi-même) : couvre les 4 langages, mais pas l'analyse des PR. Il lui faut un serveur joignable depuis GitHub Actions.
- **Alternatives gratuites pour un dépôt privé** :
  - Qodana Community : fait échouer le job (code 255) quelle que soit la branche visée, mais ne couvre pas JS/TS.
  - Qlty : statuts de PR inclus dans l'offre gratuite, gate à confirmer.
  - Semgrep : surtout des règles de sécurité.
  - Payants ou réservés à l'open source en privé : CodeQL, Codacy, DeepSource.

### Complément du 15/12 : mise en place avec SonarQube Cloud

- **Analyse lancée par la CI, pas l'analyse automatique** : les deux ne cohabitent pas. Si l'analyse automatique est active, l'analyse lancée par la CI échoue. On la coupe dans *Administration > Analysis Method*. Un `sonar-project.properties` présent au moment de l'import fait proposer l'analyse par la CI.
- **Un outil d'analyse par langage** :
  - `sonarqube-scan-action` (SonarScanner CLI) n'analyse pas le C#, qui demande SonarScanner for .NET.
  - Pour le Java construit avec Maven, Sonar déconseille la CLI au profit de son plugin Maven.
  - Dernière version majeure de l'action : v8. Elle vérifie la signature du scanner par défaut. La v6 a changé le format de `args`.
- **Monorepo** : un projet SonarQube Cloud par module, tous liés au même dépôt. Ce n'est possible qu'avec l'analyse lancée par la CI. La limite de 50 000 lignes vaut pour toute l'organisation, pas par projet.
- **Analyse sans secret** (`sonarqube-auth-action`, par OIDC) : l'action récupère un jeton à courte durée, ce qui évite de stocker `SONAR_TOKEN`. Un admin de l'organisation doit l'activer (*Administration > Organization settings > Analysis*). Complément du 15/12 :
  - **Offre Free** : disponible, d'après le blog Sonar (« on every SonarQube Cloud plan, including the Free plan »).
  - **Jeton** : valable 30 minutes par défaut, 120 au plus, réglable par un admin du projet. L'étape d'auth se place juste avant le scan. Pour .NET, le jeton doit encore être valide entre `begin` et `end`, donc pendant tout le build.
  - **Forks** : pas de jeton pour les PR venant d'un fork.
  - **Dependabot** : GitHub traite ses PR « as if opened from a repository fork ». DÉDUIT : l'auth échoue et le job Sonar devient rouge, à tester. Avec `SONAR_TOKEN`, il faudrait aussi copier le secret dans les secrets Dependabot, comme pour `ACTIONS_LOCK_TOKEN`.
  - **Portée** : tout workflow du dépôt peut obtenir un jeton, sur n'importe quelle branche.
  - **Pas d'effet** sur l'IDE, qui garde le jeton utilisateur de chacun, ni sur une analyse lancée en local (DÉDUIT).
  - **Exemples officiels** : aucun pour Maven ou .NET, seulement pour l'action, Gradle et un monorepo.
  - **Erreurs annoncées** : « Access denied » (option désactivée), « not bound to a SonarQube Cloud project », « Provide the project_key » (plusieurs projets).
  - Action en v1.2.0 (10/12/2026).
- **SonarQube for IDE**, en mode connecté (VS Code, IntelliJ, Visual Studio) :
  - Chacun doit créer un jeton utilisateur (pas un jeton de projet). Région EU par défaut.
  - L'IDE peut écrire la liaison dans `.sonarlint/` (organisation et clé de projet), un fichier à commiter pour la partager.

### Complément du 28/12 : le C#

Notre contrôle Sonar saute le C# avec un avertissement et reste vert. Comment le faire analyser ?

- **Il faut une deuxième analyse, dans un autre projet Sonar.** SonarScanner for .NET ne lit pas les fichiers Java : il ne peut pas remplacer l'action. Et deux analyses d'un même projet ne s'additionnent pas, la seconde efface la première.
- **Il entoure la compilation** : `begin`, `dotnet build`, `dotnet test`, `end`. `begin` se lance dans le dossier d'où part ensuite `dotnet build`.
- **Il ne lit ni `SONAR_TOKEN` ni `sonar-project.properties`** : le jeton se passe à `begin` et à `end` (`/d:sonar.token=`), les réglages à `begin`. Avant la version 12, la présence du fichier faisait échouer l'analyse.
- **Couverture** : `dotnet test --collect:"XPlat Code Coverage;Format=opencover"` (paquet `coverlet.collector`, déjà dans nos trois projets de tests), lue avec `sonar.cs.opencover.reportsPaths`.
- **Plusieurs projets sur un même dépôt** : menu **+** > *Analyze new project* > *Setup a monorepo*, à la main ou avec un fichier JSON qui donne les clés. Une clé est unique pour tout SonarQube Cloud. La doc ne réserve pas cette façon de faire à une offre payante, et les lignes d'un projet public ne comptent pas dans la limite de l'offre Free.
- **Autre voie, pas essayée** : le paquet `SonarAnalyzer.CSharp` applique les règles pendant la compilation, sans projet Sonar, mais sans couverture ni code répété.

Essai du 28/12 sur un poste, avec un SonarQube Community jetable (image `sonarqube:26.12.0.136340-community`), sur le code de `dev` (`338992b`) :

| Service | Lignes | Couverture | Répété | Remarques |
|---|---|---|---|---|
| Catalog | 650 | 93,6 % | 0 % | 7 |
| Order | 1 993 | 91,5 % | 4,6 % | 23 |
| Saga | 1 374 | 92,7 % | 0 % | 11 |

Aucun bug, aucune vulnérabilité. Tout le code répété d'Order est dans une migration, écrite par l'outil : avec `sonar.cpd.exclusions=**/Migrations/**`, il tombe à 0 %. Chaque projet étant lu seul, le code recopié entre Order et la Saga (dette DL-12) reste invisible. Avec un fichier sans test et une condition toujours vraie ajoutés exprès à Catalog, la gate passe au rouge et `end` rend une erreur.

## Sources

- Offres SonarQube Cloud : https://docs.sonarsource.com/sonarqube-cloud/administering-sonarcloud/managing-subscription/subscription-plans (« Only main branch analysis » ; PR « Only if the target branch is the main branch » ; gates personnalisées « Not available »).
- Retour à l'offre Free : https://docs.sonarsource.com/sonarqube-cloud/administering-sonarcloud/managing-subscription/changing-plan (les PR restent analysées, mais « you cannot access them »).
- Quality gates SonarQube Cloud : https://docs.sonarsource.com/sonarqube-cloud/improving/quality-gates/ (une gate peut « fail your CI pipeline »).
- Free OSS : https://community.sonarsource.com/t/introducing-the-new-free-oss-plan-in-sonarqube-cloud/176923.
- Bourse de recherche Sonar : https://www.sonarsource.com/research-grant/.
- Community Build :
  - https://docs.sonarsource.com/sonarqube-community-build/analyzing-source-code/languages/overview
  - https://docs.sonarsource.com/sonarqube-community-build/analyzing-source-code/analysis-overview
- Qodana :
  - offres : https://www.jetbrains.com/help/qodana/pricing.html
  - quality gate : https://www.jetbrains.com/help/qodana/quality-gate.html (« exit code 255, which makes a CI/CD workflow or pipeline fail »)
- Autres outils :
  - CodeQL : https://docs.github.com/en/code-security/code-scanning/introduction-to-code-scanning/about-code-scanning (licence Code Security exigée en privé)
  - Codacy : https://www.codacy.com/pricing
  - DeepSource : https://deepsource.com/pricing
  - Semgrep : https://semgrep.dev/pricing
  - Qlty : https://docs.qlty.sh/cloud/billing/plans.md

- C# (28/12) :
  - scanner et réglages : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/scanners/sonarscanner-for-dotnet/using et https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/scanners/sonarscanner-for-dotnet/configuring
  - versions : https://github.com/SonarSource/sonar-scanner-msbuild/releases (12.0 : « Do not fail if Sonar Properties file already exists »)
  - couverture : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/test-coverage/dotnet-test-coverage
  - jeton : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/analysis-parameters/parameters-not-settable-in-ui (« not supported by SonarScanner for .NET »)
  - deux analyses d'un même projet : https://community.sonarsource.com/t/sonarqube-results-get-overwriten-by-the-last-subproject-sonar-task/84065 (« Analysis isn't additive »)
  - offres et lignes comptées : https://www.sonarsource.com/plans-and-pricing/sonarcloud/ (« Only LOCs from your private projects are counted »)
- Mise en place (15/12) :
  - analyse automatique et analyse par la CI : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/automatic-analysis
  - C# : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/languages/csharp (« C# analysis requires the SonarScanner for .NET »)
  - monorepo : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/monorepo-support
  - analyse sans secret : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/ci-based-analysis/secretless-analysis
  - versions de l'action : https://github.com/SonarSource/sonarqube-scan-action/releases
  - analyse sans secret :
    - offre Free : https://www.sonarsource.com/blog/inside-secretless-analysis/
    - action d'auth : https://github.com/SonarSource/sonarqube-auth-action
    - Dependabot : https://docs.github.com/en/code-security/dependabot/troubleshooting-dependabot/troubleshooting-dependabot-on-github-actions
  - mode connecté :
    - VS Code : https://docs.sonarsource.com/sonarqube-for-vs-code/connect-your-ide/setup.md
    - IntelliJ : https://docs.sonarsource.com/sonarqube-for-intellij/connect-your-ide/setup.md
    - Visual Studio : https://docs.sonarsource.com/sonarqube-for-visual-studio/connect-your-ide/setup.md

## Limites

- Les pages ont été lues par un sous-agent, sans essai réel, sauf pour le C# (complément du 28/12).
- **Vérifié le 19/12** : `sonar.qualitygate.wait=true` marche sur SonarQube Cloud. Le scanner écrit « QUALITY GATE STATUS » et fait échouer le job quand la gate ne passe pas, même quand elle n'est pas calculée : run 50546790543, où Sonar affichait sur GitHub « Quality Gate not computed » et le scanner « FAILED ».
- **Non vérifié** :
  - l'analyse des PR dans Free OSS ;
  - la gate bloquante de Qlty et de Semgrep ;
  - les langages de Qlty ;
  - avec l'offre Free : le mode connecté sur un projet privé (la doc ne cite aucune offre) ;
  - analyse sans secret : le jeton OIDC pour une PR Dependabot ;
  - le nom et le format du fichier de liaison de `.sonarlint/` (seul un blog tiers cite `connectedMode.json`).
- **Déduit, à tester avec une PR d'essai** : avec l'offre Free, si la branche principale de Sonar était `main`, le résultat d'une PR vers `dev` ne serait pas consultable. Ça ne nous concerne plus : la branche principale côté Sonar est `dev`. Le projet a été créé avec `master`, pas avec la branche par défaut du dépôt : elle a été renommée `dev` le 19/12, après l'échec de l'analyse de `dev` (« Organization is not allowed to access data from non main branches »).
- **Déduit le 20/12, à voir au premier module** : dans `sonar.yml`, l'étape « Download CI test artifacts (coverage) » ne passe ni `github-token` ni `run-id`. `download-artifact` cherche alors « from the current repository and the current workflow run » (son `action.yml`, v8) : le run Sonar, pas celui de `ci.yml`, qui envoie les `test-output-*`. La couverture de la CI n'arriverait donc pas à Sonar. Vu dans le journal du run 50638707665 sur `dev` : `run-id` vaut celui du run Sonar, et « Found 0 artifact(s) » (aucun module encore). À corriger dans GF-92.
- **Vérifié le 23/12 (GF-92, PR #48)** : sur la PR #46, Sonar affichait bien 0 % alors que les tests passaient. En appelant `sonar.yml` depuis `ci.yml` après les tests (`workflow_call`), le rapport arrive : « Found 1 artifact(s) », 98,1 % de couverture sur le nouveau code, « QUALITY GATE STATUS: PASSED » ([run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51314302268)). Python seulement : pour le C#, voir le complément du 28/12.
- **C#, essayé le 28/12 seulement avec un SonarQube Community local** : rien n'a été envoyé à SonarQube Cloud. Pas trouvé dans sa doc : ce qui arrive à une PR quand la branche principale du projet n'a encore jamais été analysée.
- Les offres changent souvent : relire les pages de prix avant de choisir.

## Pourra resservir pour

- GF-74 (qualité du code et quality gate bloquante).
- GF-66 (pipeline CI).
- Comparaison de deux solutions CI/CD demandée par la consigne.
