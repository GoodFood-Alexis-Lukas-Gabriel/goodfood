# Résultats des tests dans une PR

## Question

27/12/2026. Comment voir quels tests ont échoué sans ouvrir le journal d'un job, et pourquoi l'action `mikepenz/action-junit-report`, déjà dans `ci.yml`, ne montrait aucun test en échec ? Demandé par GF-97, après la comparaison avec Jenkins, où un test en échec se lit en un clic.

## Réponse

- **Ce qui n'allait pas** (run 52096879110, sur `dev`) :
  - l'action essayait de créer un contrôle `tests (<module>)` et GitHub le refusait (« Resource not accessible by integration »), car le jeton du job ne fait que lire. Elle restait verte ;
  - elle ne lit que le format JUnit, alors que `dotnet test` écrit du TRX : les 249 tests de Catalog, d'Order et de la Saga comptaient pour 0 dans le résumé du run. La gateway, Notification et Payment y étaient comptés, mais sur trois lignes chacun, une par motif de fichiers (vu en rejouant l'action avec ces réglages) ;
  - le rapport de Payment n'était pas joint au run : son dossier `test-results/` manquait dans la liste.
- **Retenu : pas de contrôle à part** (`annotate_only: true`). Le total de chaque module, puis le nom, le message et la pile de chaque test en échec, vont dans le résumé du run ; chaque échec est aussi une annotation du run.
- **Écarté : donner `checks: write` au job.** Il exécute du code que l'équipe n'a pas écrit (dépendances, greffons de build). Avec ce droit, un paquet piégé pourrait créer un contrôle vert nommé `secrets` ou `ci-gate`, au nom de GitHub Actions, comme les vrais. La doc de GitHub déconseille aussi de créer un contrôle avec ce jeton : il peut se rattacher à un autre workflow.
- **.NET : l'outil [`trx2junit`](https://www.nuget.org/packages/trx2junit) 2.1.0** (licence MIT) écrit une copie JUnit à côté du TRX. Écartés : le paquet `JunitXml.TestLogger`, à ajouter dans chaque projet de tests et qui changerait aussi le build de Jenkins ; un script de conversion à nous, à entretenir.
- **Durée** : 90 jours, le plus qu'un dépôt public permet, au lieu de 7. Un run de la CI pèse environ 0,6 Mo.

## Sources

- L'action à la version utilisée : [`action.yml`, `src/main.ts`, `src/testParser.ts`](https://github.com/mikepenz/action-junit-report/tree/v6.7.1).
- GitHub : [contrôles créés avec le jeton du job](https://docs.github.com/en/pull-requests/how-tos/merge-and-close-pull-requests/troubleshooting-required-status-checks), [droits des PR de Dependabot](https://docs.github.com/en/code-security/reference/supply-chain-security/troubleshoot-dependabot/dependabot-on-actions), [10 annotations d'erreur par étape](https://github.com/actions/toolkit/blob/main/docs/problem-matchers.md).
- Essais du 27/12/2026 sur un poste, avec le code de l'action et les rapports du run 52096879110 : 153 tests lus pour Order après `trx2junit`, lancé dans l'image `mcr.microsoft.com/dotnet/sdk:10.0`. Puis deux petits projets jetables, l'un en xUnit et l'autre en pytest, avec un vrai test en échec chacun, passés par les étapes et les réglages de `ci.yml` : le nom, le message et la pile sortent, et l'étape échoue.

## Limites

- Quand beaucoup de tests échouent, tout n'est pas affiché : GitHub garde 10 annotations par étape, et l'action coupe les piles du résumé au-delà d'environ 50 000 caractères (essayé avec 20 échecs très longs : 7 piles affichées). Le rapport joint au run les a toutes.
- Pour .NET, l'annotation d'un échec désigne le bon fichier, mais toujours sa première ligne, et seulement si le fichier porte le nom de la classe de tests. La bonne ligne est dans la pile, dans le résumé. Pour pytest, l'annotation tombe sur la bonne ligne.
- `trx2junit` n'a pas eu de nouvelle version depuis février 2024. S'il cesse de marcher, son étape fait échouer le job, même avec des tests verts : la retirer rend la CI, et ne fait perdre que l'affichage, car `dotnet test` échoue tout seul sur un test rouge.
- Dependabot ne suit pas la version de `trx2junit`, écrite dans `ci.yml`, comme celle d'`uv`.
- Un module dont les tests n'écrivent pas de JUnit ni de TRX compte 0 test sans échouer (`require_tests: false`).
- Une page web (React) ou l'application mobile devront écrire un rapport JUnit pour apparaître : rien n'est prévu pour elles.

## Pourra resservir pour

- GF-66 (chaîne GitHub Actions) et GF-94 (premier module Node).
- La soutenance : montrer un test en échec dans GitHub Actions et dans Jenkins.
