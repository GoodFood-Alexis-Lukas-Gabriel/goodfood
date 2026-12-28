# DevSecOps et politique de sécurité

Une note est une piste, pas une décision (voir `README.md`).

## Question

Date : 2026-12-13. Ce que le cours DevSecOps apporte au POC pour la démarche DevSecOps et la politique de sécurité, par rapport à ce que `docs/` et les workflows prévoient déjà.

Pourquoi, critères cités :
- Grille : « Le schéma du cycle de vie de développement de logiciel de l'application a développer présente les différentes phases. Il tient compte de la démarche DevSecOps. »
- Grille : « les axes principaux de la politique de sécurité proposée garantissent la protection du SI dans lequel l'application à développer est intégrée. La politique de sécurité prend en compte le principe d'amélioration continue »
- Grille : « les différents types de tests sont correctement positionnés dans le pipeline CI/CD proposé. »
- Consignes §3 : « L'inventaire du parc applicatif », « La mise en place de scans de sécurité », « La supervision des applications et infrastructures », « L'analyse des risques et mise en place d'une technique de gestion des risques ou de gestion des incidents de sécurité ».
- Consignes §2 : types de tests « et leur place dans le pipeline CI/CD », sans présenter d'outils.

## Réponse

### Ce que le cours dit (résumé)
Le cours est un atelier « Shift Left » : chercher les failles le plus tôt possible, car les corriger au codage coûte moins qu'en production. Il enchaîne 6 contrôles sur une appli PHP volontairement trouée, puis les met dans un workflow GitHub :
1. secrets (TruffleHog) : un secret poussé reste dans l'historique ; remède = `.env` ignoré par Git, puis injection par la plateforme ;
2. linter : code propre = moins de bugs ;
3. SAST (Semgrep) : lit le code sans l'exécuter, donne des faux positifs ;
4. SCA (Trivy fs) : dépendances comparées aux CVE, inventaire des composants périmés ;
5. infrastructure (Trivy image) : l'image de base vieille a fait remonter plus de 1600 failles, une image récente a supprimé les CRITICAL ;
6. DAST (ZAP, tests manuels) : application lancée, vue de l'extérieur ; placé plus tard, en pré-production.
La fin du cours ouvre sur « Et ensuite » : signature des images, contrôleur d'admission, sécurité à l'exécution, scan récurrent de l'infrastructure, centralisation des vulnérabilités.

### Déjà prévu par le POC
- Secrets : Gitleaks (`security.yml`), sur tout l'historique du commit contrôlé à chaque PR et à chaque push, sur celui de toutes les branches le lundi et à la main ; Trivy avec scanner de secrets.
- SCA et configuration : Trivy fs (CRITICAL/HIGH bloquants), `dependency-review` sur PR.
- Images : scan Trivy après build dans `cd.yml` (d'après `docs/ci-cd.md`).
- Qualité statique : SonarQube/SonarCloud avec Quality Gate bloquant (`sonar.yml`, inactif sans `SONAR_TOKEN`).
- Passage hebdomadaire de `security.yml` (cron du lundi), permissions CI réduites (`contents: read`).
- Scénario d'échec de démonstration (`demo-failure.yml`) ; tâches de `docs/qualite-exploitation.md` §2 : stratégie de tests, branches protégées, rôles Keycloak, journalisation des actions sensibles.

### Ce que le cours ajoute (pistes)
1. **Schéma du cycle de vie en boucle, avec un contrôle de sécurité par phase** (code : secrets, lint, SAST ; build : SCA ; image : Trivy ; pré-prod : DAST ; exploitation : supervision, scan récurrent ; retour vers la planification). Sert : « cycle de vie ... tient compte de la démarche DevSecOps ».
2. **Dire explicitement ce que le POC ne fait pas : SAST et DAST.** Le grep sur `docs/` et `.github/workflows/` ne trouve ni Semgrep, ni CodeQL, ni ZAP. Sonar fait de l'analyse de code mais le cours distingue SAST (code) de DAST (application lancée). Piste : les placer dans le schéma et la politique, avec le DAST en pré-production (Minikube) même s'il reste manuel ou décrit seulement. Sert : types de tests dans le pipeline ; attributs de qualité (sécurité).
3. **Politique de sécurité = ces contrôles + boucle d'amélioration continue.** Le cours propose un scan récurrent hors déploiement (une faille sort sans redéploiement) et un outil central qui rassemble les rapports. Le cron hebdomadaire de `security.yml` en est une version simple, à présenter comme telle. Sert : « amélioration continue ».
4. **Inventaire du parc applicatif** : le cours le fait par SCA (liste des composants et de leurs versions). Piste : lier l'inventaire des services du POC (5 services, 2 applis, images, dépendances) à la sortie du scan ; le cours ne parle pas de SBOM, ne pas l'affirmer. Sert : consignes §3, premier point. Vérifié le 18/12 dans la documentation de Trivy (pas dans le cours) : `trivy image --format cyclonedx --output <fichier> <image>` produit la liste des composants d'une image (SBOM) ; ce format coupe la recherche de failles, sauf avec `--scanners vuln`.
5. **Place des incidents de sécurité dans la boucle** : une faille trouvée par un scan, ou un secret détecté, déclenche correction puis nouveau passage du pipeline (le cours le montre pour les secrets, le SCA et l'image : avant/après). Piste : réutiliser le scénario « secret détecté ou scan en échec » de `docs/qualite-exploitation.md` comme exemple de gestion d'incident. Sert : consignes §3, dernier point (la méthode de gestion des risques de projet est dans `risk-management.md`).
6. **Supervision** : le cours n'en traite que comme « scan récurrent ». La supervision du POC (Prometheus, Grafana, journalisation) vient de `docs/`, pas du cours.
7. Éléments « Et ensuite » (signature d'images, contrôleur d'admission, outil à l'exécution) : à citer au plus comme évolutions possibles, pas dans le POC.

### Ce que `docs/` ne couvre pas encore
SAST/DAST nommés ; schéma de cycle de vie avec les contrôles par phase ; inventaire du parc applicatif ; politique de sécurité rédigée comme un tout (axes, amélioration continue) ; moindre privilège hors CI (rôles Keycloak seulement listés en sous-tâche).

## Sources
Cours (relatifs au dossier de cours) :
- `B1_Cours/DevOps/DevSecops.pdf` (lu en entier, 1048 lignes de texte, support du 19/03/2026).

Dépôt :
- `docs/ci-cd.md`, `docs/qualite-exploitation.md` (§2), `.github/workflows/security.yml` (lu en entier), `.github/workflows/ci.yml` (en-têtes de jobs), `.github/CLAUDE.md`.
- Consignes (§2, §3) et grille : textes extraits dans le dossier temporaire de la séance.

Documentation :
- Trivy, guide SBOM (`docs/guide/supply-chain/sbom.md` du dépôt `aquasecurity/trivy`), lu par Context7 le 18/12/2026.

## Limites
- Non lus : `B1_Cours/DevOps/` autres fichiers (installation du lab, VM, `vulnweb`), `B3_Cours/CyberSecu/` (aucun fichier ouvert), `B1_Cours/Audit/` (seulement une recherche de mots, pour « inventaire » : rien d'utile sur le parc applicatif logiciel).
- `docs/architecture-technique.md` et `ci.yml` ne sont lus que par recherche de mots et en-têtes : une pratique de sécurité qui s'y trouverait sous un autre mot m'a échappé possiblement.
- La grille extraite ne contient pas les mots « moindre privilège » ni « supervision » : le critère de moindre privilège n'est pas cité ici.
- Le cours a des outils différents de ceux du POC (TruffleHog contre Gitleaks, Semgrep) et un exemple PHP ; rien n'est testé sur le POC. Les moteurs de scan du dépôt ne sont pas exécutés ici.
- Les résumés de `ci-cd.md` ne prouvent pas que les workflows passent.

## Pourra resservir pour
Schéma du cycle de vie DevSecOps, section politique de sécurité du dossier, placement des tests dans le pipeline, soutenance (questions SAST/DAST), tâches de sécurité de `docs/qualite-exploitation.md` §2 (secret détecté ou scan en échec).
