# GoodFood

POC du projet CESI Bloc 3 — Développement des applications logicielles.

## Commencer

- [Cadrage du POC](docs/cadrage-poc.md)
- [Consignes d'évaluation et décisions](docs/consignes-et-decisions.md) :
  les exigences établies et les choix encore à discuter
- [Architecture technique](docs/architecture-technique.md)
- [Plan de réalisation](docs/plan-realisation.md)
- [Qualité et exploitation](docs/qualite-exploitation.md)
- [CI/CD](docs/ci-cd.md)
- [Pilotage et soutenance](docs/pilotage-soutenance.md)

Les documents de `docs/` priment sur le travail du bloc 1 (`GoodFood_BLOCK1/`,
hors Git), qui n'est qu'un historique.

## Lancer GoodFood

GoodFood tourne dans un petit cluster Kubernetes, sur son PC. Il faut Docker et quelques outils :
[les installer](infra/minikube/README.md#prérequis). Puis, à la racine du dépôt (dans Git Bash sous
Windows) :

1. Démarrer le cluster : `bash infra/minikube/start-cluster.sh`.
2. Installer GoodFood : `bash infra/minikube/deploy-goodfood.sh`. La première fois, il demande un
   [jeton GitHub](infra/minikube/README.md#le-jeton-github-au-premier-lancement), pour télécharger nos
   images.
3. Lancer la commande qu'il affiche à la fin, et garder ce terminal ouvert : le
   [site client](apps/customer-web/README.md) s'ouvre sur `http://localhost:8080`, avec un
   [compte de démonstration](infra/keycloak/README.md#les-comptes-de-démonstration).

[Montrer la connexion et la gateway](docs/login-and-gateway-demo.md) fait passer une commande depuis un terminal, sans
le site. En cas de panne, le [README de Minikube](infra/minikube/README.md) dit quoi faire pour chaque message.

## Travailler avec l'IA

L'équipe travaille avec Claude Code.

- [Guide pratique](docs/workflow-ia.md) : où sont les instructions et quelques
  demandes utiles.
- [Installation des outils IA](docs/installation-ia.md) : Context7, Jira et
  Playwright.
- [Connexion GitHub et Jira](docs/connexion-git-jira.md) : pour relier les
  tâches `GF-…` au code.
