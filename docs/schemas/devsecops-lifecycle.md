# Cycle de vie DevSecOps

![Une boucle de huit phases : planifier, coder, construire, tester, publier, déployer, exploiter, surveiller. Chaque phase montre le métier qui agit et son contrôle de sécurité. Une alerte ou une faille ramène à la planification.](devsecops-lifecycle.png)

Source du dessin : [schemas.html](schemas.html#devsecops-lifecycle). État du dépôt au 28/12/2026.

**Le message :** la sécurité n'est pas une étape à la fin. Chaque phase a son contrôle, et ce qu'on apprend en exploitation ramène au début.

## À dire à l'oral (environ deux minutes)

Suivre les numéros avec le doigt ou le pointeur.

> Voici le chemin d'une idée jusqu'à sa mise en service, puis son retour. Chaque fiche donne la phase, le métier qui agit et, en vert, le contrôle de sécurité.
>
> 1. **Planifier.** La MOA dit le besoin, l'architecte garde la cohérence des contrats entre les services, la sécurité pointe les risques. Une story sans critères écrits ne part pas en développement.
> 2. **Coder.** Le développeur écrit le code et ses tests. Un mot de passe oublié dans le code est refusé dès le commit. La CI le cherche de nouveau, car un contrôle fait sur le poste se contourne.
> 3. **Construire.** La pull request lance la chaîne automatique, tenue par le DevOps. Elle scanne aussi les dépendances : le code des autres peut avoir une faille.
> 4. **Tester.** Les tests vérifient aussi les droits : sans identité, ou avec le mauvais rôle, la demande est refusée. Si un contrôle échoue, c'est la flèche rouge : retour au code. Si tout passe, on fusionne.
> 5. **Publier.** L'image du service est scannée. Une image vulnérable n'est pas déployée.
> 6. **Déployer.** Le DevOps installe la version sur le cluster, et les secrets restent hors de Git. La MOA valide la recette.
> 7. **Exploiter.** Une faille peut être découverte sans que notre code ait changé. On la cherche donc chaque semaine.
> 8. **Surveiller.** Un tableau de bord montre ce que fait GoodFood, et une alerte s'y allume quand un incident arrive.
>
> Et on revient au début : l'alerte ou la faille devient un ticket, et la boucle repart. Nous l'avons vécu : une faille signalée le 13 décembre dans un outil de notre chaîne, corrigée le 19.
>
> À retenir : la sécurité n'est pas une phase de plus, elle est dans toutes les phases.

## Les métiers et ce qu'ils se passent

Un critère voisin (1 point) demande les métiers et leurs interactions. Les flèches du schéma sont ces passages de main.

| Métier | Ce qu'il fait | Ce qu'il reçoit | Ce qu'il passe | Dans nos documents |
|---|---|---|---|---|
| **MOA** (maîtrise d'ouvrage) | Dit le besoin, fixe les priorités, accepte le résultat | Du DevOps : une version déployée à essayer | Au développeur : une story prête. À la fin : la recette validée | Product Owner |
| **Architecte** | Garde la cohérence des contrats entre services et des décisions | De la MOA : le besoin | Au développeur : les contrats d'API et de messages | Référent technique |
| **Développeur** | Écrit le code et ses tests, corrige | De la MOA et de l'architecte : la story et ses contrats. De la chaîne : un contrôle en échec | Au DevOps : une pull request avec ses tests | Les trois membres, un par technologie |
| **DevOps** | Tient la chaîne automatique, le cluster et la surveillance | Du développeur : une pull request, puis du code fusionné | À la MOA : une version déployée. À la sécurité : les rapports de scan et les alertes | Développeur Spring Boot, lot plateforme |
| **Sécurité** | Cote les risques, dit ce qui bloque, suit les scans | Du DevOps : les rapports et les alertes | À la MOA : un ticket pour chaque faille à corriger | Référent qualité et sécurité |

La correspondance entre ces métiers, cités par la consigne, et nos rôles est notre lecture. **À faire avant l'oral :** le livret écrit encore « à désigner » en face du Product Owner et des deux référents ([livret](../livret-scrum.md#1-équipe-et-rôles) §1).

## Les phases, avec les mots de la consigne

| Consigne | Sur le schéma |
|---|---|
| Développement | 2. Coder |
| Intégration | 3. Construire et 4. Tester, à chaque pull request, jusqu'à la fusion dans `dev` |
| Tests | 4. Tester, puis les tests d'après le déploiement ([tests-in-pipeline.md](tests-in-pipeline.md)) |
| Déploiement | 5. Publier l'image, 6. Déployer |
| Monitoring | 8. Surveiller |
| Maintenance | 7. Exploiter, puis le retour à 1. Planifier |

## Questions probables du jury

**« Où est la phase de sécurité ? »**
Il n'y en a pas : elle est dans les huit. Plus un problème est vu tôt, plus il est simple à corriger. Un secret refusé au commit n'a jamais quitté le poste. Vu plus tard, il faut le changer partout où il sert.

**« Quelle différence entre DevOps et DevSecOps ? »**
En DevOps, ceux qui développent et ceux qui exploitent partagent une seule chaîne automatique. En DevSecOps, la sécurité entre dans cette même chaîne : un contrôle automatique à chaque phase, au lieu d'un audit à la fin.

**« Qu'est-ce qui empêche de fusionner avec un contrôle rouge ? »**
GitHub, depuis le 25/12 : le bouton de fusion reste bloqué tant que les contrôles exigés ne sont pas verts, même pour un admin. Avant, le dépôt était privé, et l'offre gratuite n'y applique pas les protections de branche : c'était la règle de l'équipe. Elle a servi le 22/12 : la PR #33 a été refusée à cause des droits d'un pod, corrigée, puis acceptée.

**« Vous êtes trois : qui tient ces cinq métiers ? »**
Une personne en tient plusieurs : un métier est ici une responsabilité, pas un poste. (Donner les noms du livret, une fois écrits.)

**« Une faille sort dans une dépendance déjà en service : que se passe-t-il ? »**
Dependabot lève une alerte et ouvre une pull request de correction, qui repasse par tous les contrôles. Exemple vécu : le 13/12, Dependabot a signalé une faille de gravité haute dans l'action GitHub qui lance Sonar (CVE-2025-59844). La correction est entrée dans le ticket en cours (GF-66), la PR #8 a été fusionnée le 19/12, et l'alerte s'est fermée d'elle-même. Pas pour les images prises toutes faites, comme PostgreSQL ou Keycloak : aucun contrôle ne cherche leurs failles, une limite acceptée (DL-54 du [livret](../livret-scrum.md)).

**« Et si la faille n'a pas encore de correctif ? »**
Elle ne bloque pas : Trivy est réglé pour ignorer les failles sans correctif (`ignore-unfixed`). Bloquer arrêterait l'équipe sans rien réparer. La limite : la faille n'apparaît pas non plus dans le rapport complet.

**« Qu'est-ce qui tourne vraiment aujourd'hui ? »**
Les huit. À chaque fusion dans `dev`, l'image de chaque service est construite, scannée, puis installée sur un cluster Minikube neuf ([run du 26/12](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51989462108)). Une limite connue : Sonar ne lit pas encore notre code C# (détail dans [tests-in-pipeline.md](tests-in-pipeline.md#questions-probables-du-jury)). Prometheus et Grafana s'installent à la suite, avec quatre alertes. Trois ont été provoquées exprès dans un cluster d'essai ([recherche](../recherches/prometheus-grafana-minikube.md#les-alertes-provoquées-dans-un-cluster-dessai)) ; la quatrième, sur les commandes que la Saga n'a pas su finir, s'est allumée pendant un pic de midi le 28/12, car Delivery n'est pas encore installé. Elles s'allument sur un écran : personne n'est prévenu s'il ne le regarde pas. Reste une recette du parcours complet : il lui faut Delivery, pas encore déployé.

**« Et en production ? »**
Le POC s'arrête à la recette, sur un cluster local, sans cloud. En production, la boucle serait la même, avec un environnement de plus et un test d'intrusion, que notre stratégie de tests réserve à ce moment-là (§9).

## Ce qui est « prévu »

Plus rien sur ce dessin. Un contrôle de la phase 8 n'est pas encore fait, donc pas dessiné : garder une trace des actions sensibles, par exemple qui a changé un droit ([qualité et exploitation](../qualite-exploitation.md#tâche--appliquer-la-politique-de-sécurité) §2). Le jour où il existe, l'ajouter sous « Surveiller ».

## Preuves dans le dépôt

| Élément du schéma | Preuve |
|---|---|
| 1. Critères écrits avant de coder | Definition of Ready : [livret](../livret-scrum.md#22-definition-of-ready) §2.2 |
| 1. Risques écrits | Risques cotés : [stratégie de tests](../test-strategy.md#3-risques-et-tests-par-catégorie) §3 |
| 2. Secret refusé au commit | [.pre-commit-config.yaml](../../.pre-commit-config.yaml) ; essai du 13/12 avec une fausse clé Stripe, refusée : [note](../recherches/git-hooks-monorepo.md) |
| 2. Recontrôlé par la CI | Job `secrets` de [security.yml](../../.github/workflows/security.yml) ; vert sur la PR #37 : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51017508967) |
| 3. Dépendances scannées | `dotnet restore`, dans [ci.yml](../../.github/workflows/ci.yml), compare les paquets .NET aux failles connues et prévient. Trivy (job `dependencies` de [security.yml](../../.github/workflows/security.yml)) lit la configuration (même run que ci-dessus) et les paquets : .NET depuis GF-99 (essai du 22/12 sur Order : 140 au lieu de 0, aucune faille), Java depuis GF-28 (essai du 23/12 sur la gateway : 106, tous avec leur version). Détail : [tests-in-pipeline.md](tests-in-pipeline.md#questions-probables-du-jury) |
| 3. Actions de CI figées | [actions.lock](../../.github/workflows/actions.lock), vérifié à chaque PR par [verify-actions-lockfile.yml](../../.github/workflows/verify-actions-lockfile.yml) |
| 4. Droits d'accès testés (401, 403) | Risques AUTH-1 et AUTH-2 : [stratégie de tests](../test-strategy.md#32-authentification-et-autorisation) §3.2 ; tests verts sur la PR #37 : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51017508960) |
| 4. Seuil de qualité | [sonar.yml](../../.github/workflows/sonar.yml), [sonar.md](../sonar.md) ; limite sur le C# : [tests-in-pipeline.md](tests-in-pipeline.md#questions-probables-du-jury) |
| Flèche rouge | « Critères bloquants » : [stratégie de tests](../test-strategy.md#7-place-dans-la-cicd) §7 ; ce que GitHub impose : [ci-cd](../ci-cd.md#3-protection-de-dev-et-main) §3 ; cas de la PR #33 : [les deux runs](tests-in-pipeline.md#preuves-dans-le-dépôt) |
| Fusion dans `dev`, recette validée | D-10 et D-11 : [livret](../livret-scrum.md#5-décisions-déquipe) §5 |
| 5. Image scannée avant tout déploiement | [cd.yml](../../.github/workflows/cd.yml) : `deploy-minikube` ne part pas si le job `images`, qui scanne, échoue ; cinq images scannées le 26/12 : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51989462108) |
| 6. Helm sur Minikube | Job `deploy-minikube` de [cd.yml](../../.github/workflows/cd.yml), vert dans le même run |
| 6. Secrets hors de Git | [Les Secrets du cluster](../../infra/minikube/README.md#les-secrets-du-cluster) |
| 6. Pods sans droits root | `runAsNonRoot` dans le chart de chaque service (`infra/helm/charts/`) et dans ceux des bases et de RabbitMQ (`infra/data/`) et de la supervision (`infra/monitoring/`) |
| 7. Failles cherchées chaque semaine | `schedule` de [security.yml](../../.github/workflows/security.yml), [dependabot.yml](../../.github/dependabot.yml) ; scan du 21/12, vert : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/50780504057) |
| 8. Prometheus, Grafana | [infra/monitoring](../../infra/monitoring/README.md) ; décision D-53 : [livret](../livret-scrum.md#5-décisions-déquipe) §5 ; captures : [captures/monitoring](../captures/monitoring/) |
| 8. Alerte en cas d'incident | Risque OBS-1 : [stratégie de tests](../test-strategy.md#36-exploitation) §3.6 ; pannes provoquées le 27/12 : [recherche](../recherches/prometheus-grafana-minikube.md#les-alertes-provoquées-dans-un-cluster-dessai) |
| Retour à la planification | « Amélioration continue » : [stratégie de tests](../test-strategy.md#amélioration-continue) §8 ; exemple vécu : [alerte n° 1](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/security/dependabot/1), [PR #8](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/pull/8), [ci-cd](../ci-cd.md#références-dactions-à-surveiller) |
| Métiers | Rôles : [pilotage](../pilotage-soutenance.md#tâche--désigner-les-rôles-scrum) §1 ; lot plateforme : [plan de réalisation](../plan-realisation.md#1-lot-attribué-au-développeur-spring-boot) §1 |
