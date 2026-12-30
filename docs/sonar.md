# SonarQube Cloud : analyse du code et Quality Gate

SonarQube Cloud analyse le code de chaque module et bloque une PR vers `dev`
quand la Quality Gate échoue. Ce fichier donne les choix de l'équipe et les
étapes communes. La façon de faire propre à un langage est dans le module
(voir [Ce que précise chaque module](#ce-que-précise-chaque-module)). Pour le
reste, suivre la [documentation de Sonar](https://docs.sonarsource.com/sonarqube-cloud/),
sans la recopier ici.

> **État** : mise en place en cours (GF-74). Aujourd'hui, `sonar.yml` analyse
> encore tout le dépôt comme un seul projet (`sonar-project.properties`), sur
> `dev` et les PR qui la visent, avec la couverture que les tests des modules
> Python (GF-92), Java (GF-29) et Node (GF-56) viennent de mesurer dans le même run ; il lit
> `SONAR_TOKEN` et `SONAR_ORGANIZATION` ([ci-cd.md](ci-cd.md)). Avant l'analyse,
> il compile les modules Maven, car Sonar lit aussi leurs classes compilées. Ce
> fichier décrit la cible.

## Choix de l'équipe

| Choix | Valeur | Pourquoi |
|---|---|---|
| Offre | SonarQube Cloud **Free** | Gratuite et sans limite de durée. Comparaison des outils : [recherches/code-quality-gate.md](recherches/code-quality-gate.md). |
| Découpage | **Un projet Sonar par module** | Chaque langage a son outil d'analyse (voir plus bas). Sonar conseille ce découpage pour un monorepo ([monorepo](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/monorepo-support)). |
| Branche principale côté Sonar | `dev` | C'est la branche par défaut du dépôt. L'offre Free n'analyse que la branche principale et les PR qui la visent. |
| Méthode d'analyse | Par la CI (GitHub Actions) | L'analyse automatique ne gère ni les monorepos ni la couverture, et elle fait échouer l'analyse lancée par la CI quand les deux sont actives ([analyse automatique](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/automatic-analysis)). |
| Quality Gate | « Sonar way » (par défaut) | L'offre Free ne permet pas de gate personnalisée. |
| Clé de l'organisation Sonar | Variable GitHub `SONAR_ORGANIZATION` (*Settings > Secrets and variables > Actions > Variables*) | Écrite une seule fois pour tous les modules ; chaque job d'analyse la lit. Pour une analyse en local, la passer à la main. |
| Connexion de la CI | Secret `SONAR_TOKEN`, dans les secrets **Actions** et **Dependabot** du dépôt | Avec l'offre Free, c'est un [jeton personnel](https://docs.sonarsource.com/sonarqube-cloud/managing-your-account/managing-tokens) d'un membre, qui expire : le renouveler avant sa date de fin. La copie Dependabot permet d'analyser aussi ses PR. L'[analyse sans secret](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/ci-based-analysis/secretless-analysis) a été écartée parce qu'elle ne marche pas pour les PR de Dependabot. |

Limites de l'offre Free à garder en tête :
- 50 000 lignes analysées pour **toute l'organisation**, tous projets confondus ;
- 5 membres au plus dans l'organisation Sonar ;
- les PR de `dev` vers `main` ne sont pas analysées (leur code est déjà passé par une PR vers `dev`).

## Outil d'analyse par langage

| Langage du module | Outil | Doc Sonar |
|---|---|---|
| Java (Maven) | plugin Maven `sonar-maven-plugin` | [SonarScanner for Maven](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/scanners/sonarscanner-for-maven) |
| C# (.NET) | SonarScanner for .NET (`dotnet-sonarscanner`) | [SonarScanner for .NET](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/scanners/sonarscanner-for-dotnet/introduction) |
| Python, JS/TS | action `SonarSource/sonarqube-scan-action` | [GitHub Actions](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/ci-based-analysis/github-actions-for-sonarcloud) |

L'action GitHub n'analyse pas le C#, et Sonar la déconseille pour un projet Maven.

## Ajouter un module dans Sonar

1. Dans SonarQube Cloud, créer le projet du module, lié au dépôt GitHub
   ([monorepo, étape 1](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/monorepo-support)).
   Il faut la permission *Create Projects* dans l'organisation Sonar.
2. Dans le projet, page *Branches* : vérifier que la branche principale est `dev`,
   sinon la renommer. Le projet `goodfood-poc` a été créé avec `master` : tant
   qu'elle n'était pas renommée, l'analyse de `dev` échouait (« Organization is
   not allowed to access data from non main branches »). La première analyse
   après le renommage échoue aussi (Quality Gate « not computed ») ; la suivante
   passe.
3. Dans *Administration > Analysis Method* : vérifier que l'analyse automatique est **désactivée**.
4. Écrire la clé du projet dans la configuration Sonar du module, et nulle part ailleurs.
5. Ajouter l'analyse du module à la CI, avec l'outil de son langage (GF-74).

## Dans l'IDE : SonarQube for IDE

L'extension gratuite **SonarQube for IDE** signale les problèmes pendant qu'on
écrit le code. En **mode connecté**, elle applique les règles du projet Sonar,
les mêmes que la CI.

1. Installer l'extension dans son IDE : [VS Code](https://docs.sonarsource.com/sonarqube-for-vs-code/),
   [IntelliJ IDEA](https://docs.sonarsource.com/sonarqube-for-intellij/) ou
   [Visual Studio](https://docs.sonarsource.com/sonarqube-for-visual-studio/).
2. Se faire ajouter à l'organisation Sonar de l'équipe.
3. Créer un **jeton utilisateur** sur <https://sonarcloud.io/account/access-tokens>.
   Un jeton de projet ou d'organisation ne marche pas. Le jeton reste dans l'IDE :
   jamais dans Git ni dans un fichier partagé.
4. Créer la connexion à SonarQube Cloud (région **EU**), puis lier le dossier
   du module à son projet Sonar. Suivre la page de son IDE :
   - [VS Code](https://docs.sonarsource.com/sonarqube-for-vs-code/connect-your-ide/setup) ;
   - [IntelliJ IDEA](https://docs.sonarsource.com/sonarqube-for-intellij/connect-your-ide/setup) ;
   - [Visual Studio](https://docs.sonarsource.com/sonarqube-for-visual-studio/connect-your-ide/setup).

À vérifier au premier module :
- **Mode connecté sur un dépôt privé avec l'offre Free.** La doc Sonar dit :
  « Linking a private repository requires a subscription ». Si la liaison est
  refusée, l'extension marche encore sans connexion, avec les règles par défaut
  de Sonar.
- **Partage de la liaison.** L'IDE peut écrire un fichier de liaison
  (organisation et clé du projet, sans jeton) dans `.sonarlint/`, pour que les
  autres n'aient pas à refaire l'étape 4. Son nom et son emplacement exacts
  restent à relever ; on le commite dans le module s'il ne contient aucun jeton.

## Ce que précise chaque module

Ce fichier reste commun. Le module donne ce qui dépend de son langage, dans
son `README.md` et son `CLAUDE.md` :
- la commande d'analyse en local et dans la CI (outil du tableau plus haut) ;
- le fichier qui porte sa clé de projet Sonar ;
- le rapport de couverture des tests à envoyer à Sonar ;
- les exclusions propres au module (code généré, migrations) ;
- la liaison IDE, si le fichier de liaison est commité.
