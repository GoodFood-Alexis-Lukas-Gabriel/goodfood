# GoodFood — Livret de suivi Scrum

Document **vivant** : il est mis à jour à chaque cérémonie (Daily, Sprint Planning,
Sprint Review, Rétrospective) et à chaque décision d'équipe. Il sert de trace pour
la soutenance (cf. [pilotage](pilotage-soutenance.md#tâche--maintenir-le-livret-scrum)).

Règle : toute case `_à compléter_` doit être remplie avant la fin du sprint concerné.
Le Scrum Master est garant de la tenue du livret ; chaque développeur y contribue.

---

## 1. Équipe et rôles

| Personne | Rôle(s) Scrum | Lot / périmètre principal | Stack(s) |
|---|---|---|---|
| _à désigner_ | Product Owner | Priorisation backlog, acceptation des stories | — |
| _à désigner_ | Scrum Master | Cérémonies, obstacles, tenue du livret | — |
| _à désigner_ | Référent technique | Cohérence des contrats OpenAPI/AsyncAPI et des décisions | — |
| _à désigner_ | Référent qualité / sécurité | Suivi Sonar, scans, Quality Gate | — |
| Gabriel (dév. Spring Boot) | — | Gateway, Keycloak, Notification, plateforme (EP-01, EP-09, EP-10) ; supervision et test de charge (EP-12, D-07) | `spring`, `infra` |
| Alexis (dév. ASP.NET Core) | — | Catalog, Order et Saga (EP-02 à EP-04, décision D-01) ; web (EP-07, D-03) ; contrats RabbitMQ (D-06) | `dotnet`, `react` |
| Lukas (dév. Django) | — | Payment et Delivery (EP-05, EP-06, décision D-01) | `django` |

Au premier qui a fini ses tickets : le mobile (EP-08, D-03), puis les contrats REST (GF-71) et le test du parcours complet (GF-76).

Une personne peut tenir plusieurs rôles ; les responsabilités doivent rester écrites et visibles ici.

---

## 2. Cadre de travail

### 2.1 Workflow Jira

Statuts du projet Jira, dans l'ordre où un ticket les traverse :

`À faire → En dev → En cours de revue → A tester → Terminé`

Les trois statuts du milieu sont posés par les automatisations Jira, d'après la
branche et la Pull Request du ticket (`pilotage-soutenance.md` §3). `Terminé` se
pose à la main, après les preuves de la Definition of Done. Le projet a aussi les
statuts `Ouvert` et `Annulé`, hors de ce chemin.

### 2.2 Definition of Ready

Une Story est prête si : description comprise · critères d'acceptation écrits ·
dépendances identifiées · contrat API/événement suffisamment défini · estimée ·
prenable sans nouvelle décision bloquante.

### 2.3 Definition of Done

Une Story passe à `Terminé` si : code poussé · PR revue (≥ 1 review, squash merge) ·
tests verts (`ci-gate`) · Quality Gate Sonar OK · aucun secret détecté ·
image Docker construite · probes + métriques présentes (si service) ·
doc et contrats à jour · déployable dans Minikube · critères d'acceptation démontrés.

### 2.4 Conventions Git

Clé Jira dans branche et commits · branches courtes, créées depuis `dev` · CI verte ·
squash merge vers `dev`, commit de fusion de `dev` vers `main` à la Sprint Review (D-10),
avec ≥ 1 review · règles imposées par les rulesets de `dev` et `main`
([ci-cd.md](ci-cd.md) §3). Formes et exemples : [git-conventions.md](git-conventions.md).

### 2.5 Format du Daily

Chaque Daily répond à : terminé depuis hier · prévu aujourd'hui · blocages ·
dépendances entre développeurs · risques pour la démonstration.
Les blocages notables sont reportés en [section 6](#6-registre-des-obstacles).

---

## 3. Plan des sprints

| Sprint | Objectif | Dates | Statut |
|---|---|---|---|
| Sprint 0 | Répartition, contrats, monorepo, Minikube, CI et squelettes | _à compléter_ | À venir |
| Sprint 1 | Catalogue, commande, paiement Mock et premier flux RabbitMQ | _à compléter_ | À venir |
| Sprint 2 | Saga, livraison, MongoDB et application mobile | _à compléter_ | À venir |
| Sprint 3 | Stripe, GPS temps réel, sécurité, tests et observabilité | _à compléter_ | À venir |
| Sprint 4 | Stabilisation, charge, démonstration et documentation | _à compléter_ | À venir |

Détail des stories par sprint : [cadrage §7.17](cadrage-poc.md#717-répartition-par-sprint-rappel).

---

## 4. Journal des sprints

> Dupliquer le gabarit ci-dessous pour chaque sprint. Renseigner au fil de l'eau,
> figer en Sprint Review et Rétrospective.

### Sprint 0 — Cadrage et fondations

- **Objectif mesurable** : _à compléter_
- **Dates** : _à compléter_ · **Capacité (j·h)** : _à compléter_
- **Objectif de sprint atteint ?** : _oui / partiellement / non — commentaire_

**Stories engagées**

| Clé | Titre | Resp. | Est. (j) | Statut fin de sprint | Preuve |
|---|---|---|---|---|---|
| _GF-xxx_ | _à compléter_ | | | | |

**Métriques**

| Engagé (j) | Terminé (j) | Vélocité | Reste-à-faire reporté |
|---|---|---|---|
| _—_ | _—_ | _—_ | _—_ |

**Sprint Review** — _démo réalisée, participants, retours de l'intervenant / du PO :_ _à compléter_

**Rétrospective**

| Ce qui a bien marché | À améliorer | Action corrective | Responsable | Échéance |
|---|---|---|---|---|
| _à compléter_ | _à compléter_ | _à compléter_ | | |

---

### Sprint 1 — Catalogue, commande, paiement Mock

- **Objectif mesurable** : _à compléter_
- **Dates** : _à compléter_ · **Capacité (j·h)** : _à compléter_
- **Objectif de sprint atteint ?** : _à compléter_

**Stories engagées**

| Clé | Titre | Resp. | Est. (j) | Statut fin de sprint | Preuve |
|---|---|---|---|---|---|
| _GF-xxx_ | _à compléter_ | | | | |

**Métriques**

| Engagé (j) | Terminé (j) | Vélocité | Reste-à-faire reporté |
|---|---|---|---|
| _—_ | _—_ | _—_ | _—_ |

**Sprint Review** — _à compléter_

**Rétrospective**

| Ce qui a bien marché | À améliorer | Action corrective | Responsable | Échéance |
|---|---|---|---|---|
| _à compléter_ | | | | |

---

### Sprint 2 — Saga, livraison, MongoDB, mobile

- **Objectif mesurable** : _à compléter_
- **Dates** : _à compléter_ · **Capacité (j·h)** : _à compléter_
- **Objectif de sprint atteint ?** : _à compléter_

**Stories engagées**

| Clé | Titre | Resp. | Est. (j) | Statut fin de sprint | Preuve |
|---|---|---|---|---|---|
| _GF-xxx_ | _à compléter_ | | | | |

**Métriques**

| Engagé (j) | Terminé (j) | Vélocité | Reste-à-faire reporté |
|---|---|---|---|
| _—_ | _—_ | _—_ | _—_ |

**Sprint Review** — _à compléter_

**Rétrospective**

| Ce qui a bien marché | À améliorer | Action corrective | Responsable | Échéance |
|---|---|---|---|---|
| _à compléter_ | | | | |

---

### Sprint 3 — Stripe, GPS temps réel, sécurité, observabilité

- **Objectif mesurable** : _à compléter_
- **Dates** : _à compléter_ · **Capacité (j·h)** : _à compléter_
- **Objectif de sprint atteint ?** : _à compléter_

**Stories engagées**

| Clé | Titre | Resp. | Est. (j) | Statut fin de sprint | Preuve |
|---|---|---|---|---|---|
| _GF-xxx_ | _à compléter_ | | | | |

**Métriques**

| Engagé (j) | Terminé (j) | Vélocité | Reste-à-faire reporté |
|---|---|---|---|
| _—_ | _—_ | _—_ | _—_ |

**Sprint Review** — _à compléter_

**Rétrospective**

| Ce qui a bien marché | À améliorer | Action corrective | Responsable | Échéance |
|---|---|---|---|---|
| _à compléter_ | | | | |

---

### Sprint 4 — Stabilisation, charge, démonstration

- **Objectif mesurable** : _à compléter_
- **Dates** : _à compléter_ · **Capacité (j·h)** : _à compléter_
- **Objectif de sprint atteint ?** : _à compléter_

**Stories engagées**

| Clé | Titre | Resp. | Est. (j) | Statut fin de sprint | Preuve |
|---|---|---|---|---|---|
| _GF-xxx_ | _à compléter_ | | | | |

**Métriques**

| Engagé (j) | Terminé (j) | Vélocité | Reste-à-faire reporté |
|---|---|---|---|
| _—_ | _—_ | _—_ | _—_ |

**Sprint Review** — _à compléter_

**Rétrospective**

| Ce qui a bien marché | À améliorer | Action corrective | Responsable | Échéance |
|---|---|---|---|---|
| _à compléter_ | | | | |

---

## 5. Décisions d'équipe

Journal des décisions structurantes (une ligne par décision). Reprend les points
ouverts du [cadrage §5](cadrage-poc.md#5-points-restant-à-décider-en-équipe).

| # | Date | Sujet | Décision | Alternatives écartées | Statut | Story liée |
|---|---|---|---|---|---|---|
| D-01 | 2026-12-18 | Répartition des 5 microservices obligatoires | Catalog et Order : Alexis, en ASP.NET Core. Payment et Delivery : Lukas, en Python (Django). Saga, le 23/12/2026 : Alexis, en ASP.NET Core comme Order, sans attendre la fin des autres services. Raison : le rendu est le 8 janvier 2027, et le code de Catalog et d'Order est déjà en PR (#31 à #37) | Attribuer la Saga une fois les autres services développés (choix du 18/12/2026) | Décidé | GF-20, GF-41 |
| D-02 | _—_ | Runtime Jakarta EE (ex. WildFly, Payara, Open Liberty, Quarkus…) | Sans objet : Jakarta EE est remplacé par Python (Django), voir D-09 | | Caduc | — |
| D-03 | 2026-12-23 | Répartition React Web / React Native | Web : Alexis, après la Saga. Mobile : au premier qui a fini ses tickets | | Décidé | GF-56, GF-59 |
| D-04 | _—_ | Techno temps réel Delivery Service (WebSocket / SSE / polling) | _à décider_ | | Ouvert | GF-50 |
| D-05 | _—_ | Provider d'itinéraire simulé | _à décider_ | | Ouvert | GF-54 |
| D-06 | 2026-12-23 | Responsable RabbitMQ + contrats AsyncAPI | Contrats : Alexis (GF-70), qui a déjà écrit ceux d'Order (PR #36). Installation de RabbitMQ dans le cluster : Gabriel, avec la plateforme (EP-10), dans GF-65 (D-37) | | Décidé | GF-70 |
| D-07 | 2026-12-23 | Responsable Prometheus/Grafana + test de charge | Gabriel, pour les deux : le test de charge depuis le 26/12, Prometheus et Grafana depuis le 27/12, ses autres tickets étant finis ou bloqués | Prometheus et Grafana au premier qui a fini ses tickets, après le mobile (choix du 23/12) | Décidé | GF-77 à GF-80 |
| D-08 | 2026-12-22 | Deuxième solution CI/CD | Jenkins, à comparer à GitHub Actions, qui reste la solution principale. C'est un serveur que l'équipe installe elle-même, sur un poste Linux et hors de Minikube, dont il prendrait la mémoire. Un seul poste suffit pour comparer : Jenkins n'est ni prévu ni essayé sous Windows et macOS (choix du 27/12). Il refait les mêmes étapes que GitHub Actions (trouver les modules, construire et tester, Gitleaks, Trivy, images), décrites dans un `Jenkinsfile`. Les deux partagent la liste des modules, le script qui construit et teste, l'image de Gitleaks et le seuil des scans Trivy ; Jenkins ne construit que les modules .NET, et l'analyse Sonar reste à GitHub Actions. Raison : un serveur à soi face à un service en ligne donne le plus à comparer, sans compte ni copie du code chez un autre hébergeur ([recherche](recherches/ci-cd-solutions-comparison.md)). Si Jenkins bloque dès le premier service, l'équipe passe à GitLab CI, avec les mêmes scripts | GitLab CI (trop proche de GitHub Actions) ; Argo CD (déploie, mais ne construit pas et ne lance aucun test) ; une seule solution, avec l'accord écrit de l'intervenant (3 points en jeu) | Décidé | GF-69, GF-98 |
| D-09 | 2026-12-13 | Stack du développeur Jakarta EE | Revirement : il passe de Jakarta EE à Python (Django). Raison : _à compléter par ce développeur_ | Jakarta EE | Décidé | GF-87 |
| D-10 | 2026-12-13 | Branches et recette | Les PR des stories vont dans `dev`, avec la CI (build, tests unitaires, lint) comme premier filtre. Un autre membre que l'auteur teste `dev` sur son poste (recette). `dev` passe dans `main` à la Sprint Review, quand toutes ses stories sont validées : le Product Owner ouvre la PR `dev` → `main`, un autre membre la relit. `dev` est la branche par défaut du dépôt : les PR, Dependabot compris, la visent sans réglage. Fusion en squash vers `dev`, par commit de fusion de `dev` vers `main`, pour garder sur `main` les commits des stories et leurs auteurs ; chaque ruleset impose la méthode de sa branche ([recherche](recherches/github-merge-methods.md)) | `main` seule, avec des tags `v*` pour les versions validées ; recette dans la PR, avant la fusion | Décidé | GF-26 |
| D-32 | 2026-12-22 | Paire de solutions techniques à comparer | RabbitMQ et Kafka, sur trois messages de la Saga (`OrderPlaced`, `DeliveryCreated`, `DeliveryCompleted`), avec un même consommateur Spring Boot pour les deux. Raison : la comparaison répond à « pourquoi RabbitMQ pour la Saga ? », seuls changent, d'un côté à l'autre, le broker et la façon d'attendre entre deux essais, et la démonstration montre ce que devient un message (gardé, rejoué, mis de côté), sans compte ni Internet ([recherche](recherches/technical-solutions-comparison.md)). RabbitMQ reste le choix du POC. Limite acceptée : Kafka n'est pas dans le POC, l'équipe doit l'apprendre assez pour répondre aux questions | Spring Boot et ASP.NET Core (des chiffres qui dépendent surtout des réglages) ; Minikube et Kind (peu de lien avec l'application) ; Keycloak et Auth0 (un service en ligne le jour de la démonstration) | Décidé | GF-95 |
| D-35 | 2026-12-23 | Installation de GoodFood dans Minikube | Un script, `infra/minikube/deploy-goodfood.sh`, le même sur les postes et dans la CD. Il installe deux releases Helm l'une après l'autre : les bases et RabbitMQ (`infra/data`), puis tous les services (`infra/helm`). Raison : la migration d'un service part avant tout le reste de sa release, donc avant une base qui y serait aussi. C'est la seule façon essayée qui marche dans les quatre cas : cluster neuf, mise à jour, service ajouté, service en panne ([recherche](recherches/helm-umbrella-chart.md)). Une instance PostgreSQL par service : une base coupée n'arrête pas les autres. Le critère de GF-65 se lit ainsi : une commande installe tous les services, une fois le namespace, les Secrets, les bases et RabbitMQ en place, ce que fait le script ; un fichier `values-cd.yaml` pour la CD, les postes gardant les valeurs des charts. Une image construite sur un poste (`--build`) ne sert qu'à essayer sa propre branche : la recette reste sur celles de `dev` (D-11) | Une seule release, avec les migrations après l'installation (`post-install`) ou en deux passes ; une instance PostgreSQL partagée ; la migration au démarrage de chaque pod | Décidé | GF-65 |
| D-36 | 2026-12-23 | Accès de Minikube à nos images | Les images restent privées. Chaque membre crée un jeton GitHub classique, avec le seul droit `read:packages` et une date de fin. Le script le demande une fois par cluster et le pose sur le compte `default` du namespace : tous les pods s'en servent, sans une ligne dans les charts. La CD prend son propre `GITHUB_TOKEN`. Raison : un paquet rendu public ne peut plus redevenir privé ([recherche](recherches/ghcr-private-images.md)) | Images publiques ; un champ `imagePullSecrets` dans chaque chart | Décidé | GF-65 |
| D-37 | 2026-12-23 | RabbitMQ dans Minikube | Il est installé avec les bases (`infra/data`), donc prêt avant les services : un pod, avec un disque et un nom de nœud fixe, sans lesquels les messages se perdent quand le pod est recréé. Un compte par service, limité à ses files et aux échanges communs, alors que le cadrage ne le demande que pour PostgreSQL ; le droit de créer un échange laisse aussi le supprimer, et l'échange par défaut laisse publier dans toute file. Chaque service déclare ses files à son démarrage. À la fin de l'installation, le script attend que chaque service qui se sert de RabbitMQ lise sa file, et échoue sinon, dans la CD aussi. Raison : un service comme Order se dit prêt dès que sa base répond, même si RabbitMQ le refuse. Ce contrôle ne se fait qu'à l'installation, pas en permanence. La console de RabbitMQ n'est pas exposée hors du cluster : on l'ouvre depuis le poste, par un tunnel ([recherche](recherches/postgresql-rabbitmq-minikube.md)) | RabbitMQ dans une PR à part ; des comptes créés par le script ; des files créées d'avance ; une console exposée hors du cluster ; Order qui refuse les commandes tant que la file de la Saga n'existe pas, ou qui garde un message que personne n'écoute | Décidé | GF-65 |
| D-11 | 2026-12-13 | Environnement de recette | Minikube et Helm sur le poste de celui qui teste : un script de `infra/minikube/` fixe les versions, les ressources et les addons, puis le chart Helm déploie les images que la CI construit à partir de `dev` (GHCR). Tout le monde teste les mêmes images, déployées comme pour la soutenance | Images construites sur le poste ; Docker Compose | Décidé | GF-64, GF-65 |
| D-12 | 2026-12-18 | Version de .NET de Catalog Service | Catalog Service (D-01) utilise le SDK .NET 10 (LTS), fixé par le `global.json` du module et lu par la CI | .NET 8 (version d'origine de la CI) | Décidé | GF-34 |
| D-40 | 2026-12-23 | Variante de Spring Cloud Gateway | WebFlux. Les routes sont dans un fichier YAML, la sécurité et les erreurs en Java. Raison : la gateway n'a ni base ni règle métier, donc aucun code bloquant à écrire, que WebMVC aurait simplifié. S'y ajoute un relais WebSocket éprouvé, utile seulement si D-04 retenait WebSocket. Coût accepté : ses quelques classes s'écrivent en Reactor, un style moins courant | WebMVC, dont le relais WebSocket a un mois | Décidé | GF-28 |
| D-41 | 2026-12-23 | Adresse publique de GoodFood | Une seule, `http://localhost:8080`, par la gateway, connexion comprise. Keycloak l'écrit dans chaque jeton ; dans le cluster, les services le joignent par `http://keycloak:8080`. Elle n'est réglée que dans `infra/helm/values.yaml` (`global.publicUrl`). Raison : de l'extérieur, seule la gateway doit répondre (RES-1, [stratégie de tests](test-strategy.md)), et il n'y a qu'un accès à garder ouvert ([recherche](recherches/gateway-and-keycloak.md)). La gateway relaie les pages de connexion de Keycloak (GF-29), jamais sa console d'administration | Deux adresses, une pour Keycloak et une pour la gateway : la première ouvrirait aussi la console d'administration, contre RES-1 ; le nom `keycloak` dans le fichier `hosts` de chaque poste : impossible sur un téléphone | Décidé | GF-29, GF-30 |
| D-42 | 2026-12-23 | Keycloak dans Minikube | L'image officielle, en mode développement, dans un chart à nous. La clé qui signe les jetons est fixe : le script d'installation la tire au hasard, une par cluster, et la range dans un Secret. Tout le reste est effacé avec le pod, puis refait à partir du realm : ce partage est la réponse de Gabriel du 23/12/2026. Raison : sans clé fixe, chaque pod neuf change la clé, et deux de suite font refuser les nouveaux jetons par Catalog pendant près de 5 minutes ; avec elle, aucun refus ([recherche](recherches/gateway-and-keycloak.md)). Le realm est dans ce chart (`infra/helm/charts/keycloak/realm-export.json`), parce que Helm ne lit pas un fichier rangé ailleurs | Par cette réponse : un disque gardé, car un changement du realm y est ignoré tant qu'on n'efface pas ce disque ; le même disque avec `keycloak-config-cli`, qui réapplique le realm, un outil de plus à chaque installation. Par la conception, sans question posée : rien de gardé, pas même la clé ; une base PostgreSQL ; une image à nous ; un opérateur ; un chart tiers | Décidé | GF-30 |
| D-43 | 2026-12-23 | Où se vérifient le rôle et le propriétaire | Dans chaque service, après son propre contrôle du jeton : lui seul sait à qui est une commande ou une mission, et un autre pod peut l'appeler sans passer par la gateway. La gateway vérifie le jeton de chaque requête et une seule règle de rôle, demandée par GF-31 : les missions du livreur exigent `COURIER` chez elle et dans Delivery. Une seule route d'API passe sans jeton, celle des webhooks Stripe, que protège leur signature ([architecture §2](architecture-technique.md#2-authentification)) | Toutes les règles de rôle dans la gateway : celles de chaque service y seraient recopiées | Décidé | GF-31, GF-90 |
| D-44 | 2026-12-23 | Linter des modules Java | SpotBugs, au seuil par défaut, lancé par `mvn verify` : il cherche les fautes probables dans les classes compilées, sur le poste comme dans la CI, et arrête la construction s'il en trouve une | Checkstyle (surtout du style et des tailles) ; PMD (recoupe Sonar) ; Error Prone (touche aux options du JDK) | Décidé | GF-28 |
| D-45 | 2026-12-23 | Notification Service dans le cluster | Il garde en mémoire les messages déjà traités, sans base de données : au pire, après un redémarrage, un message est traité deux fois, ce qui n'est pas grave pour un e-mail (DL-45). Il n'a donc qu'un pod, car deux ne partageraient pas cette mémoire : 256 Mio demandés, 384 au plus (235 au pic dans le cluster, après quelques messages). Il n'a qu'un port, 8081, pour les sondes et les métriques, et pas de Service Kubernetes : personne ne l'appelle | PostgreSQL ; un fichier sur un volume | Décidé | GF-61, GF-63 |
| D-46 | 2026-12-23 | E-mails de Notification Service | Trois : « commande reçue », sur `OrderPlaced` (GF-62) ; puis, dans GF-100, « commande annulée », sur `OrderCancelled`, et « commande livrée », sur `DeliveryCompleted`, qui invite à répondre pour donner son avis. Notification est un bonus : elle n'attend pas la validation du parcours obligatoire (GF-76), mais passe après les autres tickets du développeur Spring Boot | Un seul e-mail, au paiement ou à la livraison | Décidé | GF-61, GF-62, GF-100 |
| D-47 | 2026-12-23 | À qui partent les e-mails de Notification | Par défaut, à personne : un simulateur écrit une ligne dans le journal. Les vrais e-mails partent sur demande (`NOTIFICATION_PROVIDER=mailjet`), tous à une seule adresse de démonstration, rangée avec les clés de Mailjet dans un Secret (DL-48). L'expéditeur est une vraie boîte ; personne ne traite les réponses | Demander l'adresse du client à Keycloak : son compte lirait tous les comptes ; l'ajouter au message d'Order : elle serait copiée dans chaque file | Décidé | GF-62, GF-63 |
| D-48 | 2026-12-23 | Écrire et envoyer un e-mail | Le SDK Java officiel de Mailjet, avec une version corrigée d'`org.json`, qu'il apporte ([recherche](recherches/mailjet-emails.md)). Le template est dans Git, rempli par Thymeleaf, donc relu et testé sans réseau ; le logo est joint à l'e-mail, car rien de GoodFood n'est hébergé sur Internet ([recherche](recherches/html-emails.md)). Chaque e-mail porte l'`eventId` comme nom de campagne, pour que Mailjet refuse un doublon (DL-45) | Appeler l'API de Mailjet sans SDK ; un template rangé chez Mailjet ; être prévenu par Mailjet du sort de chaque e-mail (webhook) : il faudrait une adresse visible depuis Internet | Décidé | GF-62 |
| D-49 | 2026-12-26 | Suivi d'une livraison : montrer si la position du livreur est à jour | Un petit badge sur la page de suivi, comme le « live » de Twitch : rouge quand les positions arrivent régulièrement, gris quand le suivi a un souci. L'heure de la dernière position est toujours à côté. Le tout reste discret, mais se lit d'un coup d'œil. Pour commencer, à confirmer en faisant la page de suivi et l'appli du livreur : gris quand la dernière position a plus de 30 s, et les mots « En direct » et « Hors direct » ([recherche](recherches/courier-position-freshness.md)) | Un message d'erreur au bout de 30 s ou 1 min sans nouvelles : le badge et l'heure le disent sans gêner | Décidé | GF-32, GF-56 |
| D-50 | 2026-12-26 | Ajouter des copies au pic de charge | Un HPA sur Catalog et un sur la gateway : une copie au repos, 3 au plus pour Catalog, 2 pour la gateway. Une copie de plus part quand le processeur passe 80 % de ce que le pod demande, sans la marge de 10 % que Kubernetes garde par défaut. Catalog demande autant que sa limite (500m) : c'est donc 80 % de ce qu'il peut prendre. La gateway demande aussi 500m, pour une limite de 2000m : sa copie part à 20 % de ce qu'elle peut prendre, parce que le cluster n'a que 4 CPU. Cette limite, doublée le 28/12, laisse une gateway neuve rattraper son retard (GF-113). L'adresse publique (D-41) s'ouvre avec `minikube tunnel`, qui passe par le Service : la deuxième gateway reçoit elle aussi des requêtes. Une copie attend 5 s avant de s'arrêter : sans cette pause, des requêtes étaient perdues ([recherche](recherches/kubernetes-autoscaling.md)) | Order à la place de Catalog : ses copies attendraient toutes le seul Catalog (D-17). Demander 100m, comme avant : la copie partirait à 16 % de ce que Catalog peut prendre. Garder `port-forward` : il ne parle qu'à un seul pod. Un port publié par le cluster : chacun devrait effacer le sien, avec ses données. Un Ingress : il faudrait encore un tunnel pour l'atteindre depuis le PC | Décidé | GF-68, GF-80, GF-113 |
| D-51 | 2026-12-26 | Cache de Catalog | Redis, un seul pod, installé avec les bases, sans disque. Un compte pour Catalog, qui lit, écrit et efface sans rien administrer ; le compte par défaut est coupé. Catalog marche aussi sans Redis (D-54) ([recherche](recherches/redis-cache-minikube.md)) | Une liste exacte de commandes : une commande oubliée couperait le cache, et seul le journal de Catalog le dirait. Une table de cache dans PostgreSQL : la base de Catalog est déjà près de sa limite de processeur sous la charge. Un cache dans la gateway : Order appelle Catalog sans passer par elle | Décidé | GF-105, GF-106 |
| D-52 | 2026-12-26 | Test de charge du pic de midi | k6, dans un conteneur à côté du cluster : rien à installer, un débit imposé, des courbes en direct et un rapport. Des visiteurs lisent la carte pendant que d'autres commandent. Chaque commande part deux fois en même temps, comme un double clic, et une seule doit être créée. L'essai est au rouge dès qu'une requête échoue, si Catalog ne gagne aucune copie, ou si plus de 5 % des réponses dépassent une seconde, la carte et les commandes comptées à part. Cette limite est fixée le 27/12, après la première mesure (181 et 56 ms) : au-delà d'une seconde, une personne perd le fil. Depuis le 28/12, chaque commande doit aussi être payée une seule fois : le script le vérifie dans les bases d'Order et de Payment (GF-112). Il refuse de partir si les e-mails ou les paiements ne passent pas par le simulateur. Il se joue sous Linux seulement, comme la machine où l'on déploierait. Une petite charge suit chaque déploiement de la CD, sans limite de temps ([mode d'emploi](../tests/performance/README.md), [recherche](recherches/load-testing-tools.md)) | Locust, en Python : il règle surtout un nombre de visiteurs, donc la charge baisse quand GoodFood ralentit. Le script Python des essais de GF-68 : ni courbe ni rapport. k6 installé sur chaque PC : une installation par poste, et le tunnel ouvert. k6 dans un pod : il prendrait son processeur au cluster qu'on mesure. Une limite de 300 ms : un PC occupé mettrait l'essai au rouge sans défaut. Aucune limite : une carte devenue lente passerait au vert. Demander les paiements à l'API d'Order : elle dit qu'une commande est payée, pas combien de fois | Décidé | GF-80, GF-112 |
| D-53 | 2026-12-27 | Supervision de GoodFood | Un petit chart à nous (`infra/monitoring`), avec deux pods : Prometheus lit les mesures de chaque service, de RabbitMQ et du nœud ; Grafana les montre dans un seul tableau, écrit dans Git. Il a sa propre release et son propre script, `install-monitoring.sh`, qu'on lance quand on en a besoin : en panne ou absent, il n'empêche pas GoodFood de tourner. Le script échoue si Prometheus n'arrive pas à lire un service installé. Quatre alertes, chacune avec sa tuile : un message mis de côté, une commande à reprendre à la main, au moins cinq paiements en échec en 5 minutes (seuil provisoire), un service perdu. La CI rejoue leurs cas d'essai à chaque PR. Grafana s'ouvre par un tunnel depuis le PC, jamais par la gateway (RES-1). Grafana 13.4.1 n'attend pas les 14 jours de Dependabot : la version d'avant a une faille critique ([mode d'emploi](../infra/monitoring/README.md), [recherche](recherches/prometheus-grafana-minikube.md)) | `kube-prometheus-stack` : tout prêt, mais avec des droits sur tout le cluster, et plusieurs pods de plus. Les alertes écrites dans Grafana : `promtool` ne pourrait pas les essayer. Une route de la gateway vers Grafana : une console d'administration serait ouverte de l'extérieur ; l'installer à chaque déploiement : de la mémoire prise sur chaque poste, et une panne de Grafana mettrait en erreur un déploiement réussi | Décidé | GF-77, GF-78, GF-79 |
| D-54 | 2026-12-27 | Garder les lectures de Catalog en cache | `HybridCache` de Microsoft, avec Redis derrière quand `ConnectionStrings__Redis` est donnée, sinon la seule mémoire de chaque copie. Une minute dans Redis, 5 s en mémoire : rien ne modifie un prix aujourd'hui, sauf le seed, et Order fige le prix qu'il lit (risque APP-2). Redis en panne : lecture dans la base, en moins de 5 s grâce aux délais courts de l'adresse et à `BacklogPolicy.FailFast`. Redis n'entre pas dans `/health/ready`. Proposé par Gabriel, décision d'Alexis | Aucun cache : chaque lecture d'une carte va dans la base, montée à 493m pour une limite de 500m pendant les essais de charge (D-50). `IDistributedCache` seul : pas de lecture unique quand cent requêtes demandent la même carte | Décidé, codé | GF-105, GF-106 |
| D-13 | 2026-12-18 | Accès en lecture au catalogue | JWT obligatoire et rôle `CUSTOMER` ou `ADMIN` ; un livreur (`COURIER`) reçoit un `403`, car il n'a pas besoin du catalogue dans le parcours. Décision d'Alexis | Tout utilisateur connecté, sans contrôle de rôle ; les trois rôles | Décidé | GF-35 |
| D-14 | 2026-12-18 | Règles de disponibilité du catalogue (risque APP-2) | Une règle pure de Catalog (`Domain/OrderLineRules.cs`) valide chaque ligne de commande : article connu, du bon restaurant, disponible, au prix du catalogue. Elle est testée, pas encore appelée. Le branchement est tranché par D-17 : Order lit la carte de Catalog à la création et fait ces vérifications lui-même ; cette règle de Catalog n'est donc plus appelée (à retirer ou à exposer, à décider). Décision d'Alexis | Validation seulement côté React ; validation dans Order Service avec une copie des prix | Décidé (branchement : D-17) | GF-36, GF-38 |
| D-15 | 2026-12-18 | Métriques de Catalog, Order et la Saga | OpenTelemetry (compteurs ASP.NET Core, Kestrel, runtime .NET) exporté au format Prometheus sur un port de gestion séparé (8081), que la gateway ne publie pas. L'exportateur Prometheus d'OpenTelemetry est encore en bêta. Order Service (GF-40) suit le même choix et ajoute ses compteurs : commandes créées, messages publiés, messages reçus par issue. La Saga (GF-44) aussi, avec ses compteurs : transitions par état d'arrivée, nouveaux essais, messages publiés et reçus par issue. Décision d'Alexis | `prometheus-net` (stable, mais propre à .NET) ; `/metrics` sur le port de l'API, filtré par la gateway | Décidé | GF-36, GF-40, GF-44 |
| D-16 | 2026-12-18 | Responsable et stack d'Order Service (partie de D-01) | Alexis prend aussi Order Service en ASP.NET Core (.NET 10), avec les mêmes choix que Catalog (EF Core, PostgreSQL, commande `migrate`). Décision annoncée par Alexis, à confirmer par l'équipe | Python (Django) | Décidé | GF-37 |
| D-17 | 2026-12-18 | Source du prix et du libellé d'une commande (risque APP-2) | React n'envoie que l'article et la quantité. À la création, Order lit la carte du restaurant dans Catalog (`GET /restaurants/{id}/menu`, appel HTTP direct, sans la gateway) avec le jeton du client, puis fige le libellé et le prix. Un article inconnu ou indisponible est refusé (`422`) ; Catalog injoignable donne `503`. Décision d'Alexis | Prix envoyé par React et figé sans contrôle ; vérification asynchrone par la Saga | Décidé | GF-38 |
| D-18 | 2026-12-18 | Accès aux commandes | Seul un `CUSTOMER` crée une commande, pour lui-même (claim `sub`). Il ne lit que ses commandes (`403` sinon). Un `ADMIN` lit toutes les commandes mais n'en crée pas. Un `COURIER` reçoit `403`. Création idempotente avec l'en-tête `Idempotency-Key`. Décision d'Alexis | `CUSTOMER` seul ; pas d'idempotence | Décidé | GF-38 |
| D-19 | 2026-12-23 | Contrats RabbitMQ | Exchanges `goodfood.events` (topic), `goodfood.commands` (direct) et `goodfood.dlx` ; routing keys `<service>.<fait>` et `<service cible>.<action>` ; files `<service>.commands` et `<service>.events`, chacune avec `.retry` et `.dlq` ; enveloppe JSON commune ; 3 nouveaux essais puis DLQ. Schémas identifiés par une URL (`https://goodfood.example/events/…`) et cités par leur nom de fichier, ce que la CLI AsyncAPI et les validateurs résolvent sans réseau. Contrats de la Saga, d'Order, de Payment et de Delivery dans `apis/asyncapi/` et `apis/events/`. Proposé par Alexis (18/12), responsable des contrats (D-06) ; identifiants par URL acceptés par Lukas le 23/12 | Attendre GF-70 avant GF-39 ; identifiants `urn:goodfood:…`, que la CLI AsyncAPI ne résout pas | Décidé | GF-39, GF-70 |
| D-20 | 2026-12-18 | Messagerie d'Order Service | Client officiel RabbitMQ.Client 7 (pas de framework). `OrderPlaced` part par une outbox : écrit dans la transaction de la commande, publié par une tâche de fond après confirmation du broker. Les `eventId` reçus sont gardés (inbox) dans la transaction du changement de statut. Décision d'Alexis | MassTransit 8 (enveloppe propre, v9 payante) ; publication directe après l'enregistrement | Décidé | GF-39 |
| D-21 | 2026-12-18 | Transitions de statut demandées par la Saga | `CancelOrder` annule une commande pas encore livrée ; `CompleteOrder` passe en `DELIVERED` une commande non annulée ; une demande déjà appliquée est sans effet ; une demande impossible part en DLQ. Les statuts `PAID`, `DELIVERY_PENDING` et `IN_DELIVERY` ne sont posés par aucun message pour l'instant : à brancher avec la machine d'état de la Saga (GF-41). Décision d'Alexis | `CancelOrder` seulement avant paiement | Décidé | GF-39, GF-41 |
| D-22 | 2026-12-23 | Adresses de retrait et de livraison | Le client envoie son adresse de livraison à `POST /orders` (rue, code postal, ville, pays `FR`, `BE` ou `LU`, consignes facultatives). Order lit le nom et l'adresse du restaurant dans Catalog, fige les deux adresses avec la commande et les met dans `OrderPlaced`. La Saga les recopie dans `CreateDelivery` : elle ne lit aucune base (règle « une base par service »). Décision d'Alexis | La Saga ou Delivery lisent les adresses dans Catalog et Order au moment de la livraison ; adresse prise dans le profil Keycloak | Décidé | GF-70, GF-38 |
| D-23 | 2026-12-23 | Moment du prélèvement | `InitiatePayment` autorise et prélève en une fois, sans capture quand le livreur accepte : pas de message de capture. Remplace le choix du 17/12 d'APP-4 ([stratégie de test](test-strategy.md) §10), qui était à confirmer. Un échec de livraison après paiement se rembourse à la main (D-24). Décision d'Alexis, appliquée par Lukas dans Payment (PR #46) | Autoriser à la commande, capturer à l'acceptation (APP-4) : deux messages de plus et une étape de plus dans la Saga | Décidé | GF-70, GF-49 |
| D-24 | 2026-12-23 | Échec de la création d'une livraison | Delivery publie `DeliveryFailed` (raison, par exemple `ADDRESS_OUT_OF_AREA`) quand il ne peut pas créer la livraison. La Saga passe alors en `MANUAL_INTERVENTION` : le client est déjà débité (D-23). Décision d'Alexis | Pas de message : la Saga attend la fin du délai de l'étape (APP-14) | Décidé | GF-70, GF-41 |
| D-25 | 2026-12-23 | Statuts intermédiaires de la commande | Order pose lui-même `PAID`, `DELIVERY_PENDING` et `IN_DELIVERY` en écoutant `PaymentAuthorized`, `DeliveryCreated` et `DeliveryPickedUp` (file `order-service.events`) ; la Saga n'envoie que `CancelOrder` et `CompleteOrder`. Le statut ne fait qu'avancer : un événement en retard, ou reçu après `CANCELLED` ou `DELIVERED`, est ignoré et tracé (log, métrique `outcome=ignored`) ; un événement peut sauter une étape. Codé le 24/12/2026. Complète D-21. Décision d'Alexis | Une commande de la Saga par changement de statut | Décidé, codé | GF-70, GF-41 |
| D-26 | 2026-12-23 | Événement d'annulation | Order publie `OrderCancelled` (raison, client) quand une commande passe en `CANCELLED`, pour que Notification prévienne le client (GF-100). Écrit dans le contrat, **pas encore codé** | Notification écoute `CancelOrder`, une commande adressée à Order | Décidé, à coder | GF-70, GF-100 |
| D-27 | 2026-12-23 | Paiement reçu après l'annulation | Payment n'a pas répondu à temps, la Saga a annulé la commande, puis `PaymentAuthorized` arrive : la Saga passe en `MANUAL_INTERVENTION` (`PAID_AFTER_CANCELLATION`), car le client est débité pour une commande annulée (paiement en une fois, D-23). Exception à la règle d'APP-15, qui ignore un événement qui ne correspond plus à l'état. Décision d'Alexis | Ignorer et tracer (APP-15 au pied de la lettre) : le client reste débité sans que rien ne le signale, sauf dans les logs | Décidé | GF-41 |
| D-28 | 2026-12-23 | Délais des étapes de la Saga (risque APP-14) | Paiement et création de la mission : 30 s par essai, 3 essais (le premier compris), puis `CANCELLED` ou `MANUAL_INTERVENTION`. Livraison en cours : 2 h, puis `MANUAL_INTERVENTION`. Un nouvel essai renvoie la même commande avec le même `eventId`. Valeurs par défaut de `SagaTimeouts`, changeables par configuration (`Saga__…`). Décision d'Alexis | Aucun délai pendant la livraison : une livraison jamais confirmée resterait en cours, ce qu'APP-14 interdit | Décidé | GF-41 |

---

## 6. Registre des obstacles

| # | Date | Description | Impact | Responsable | Action de résolution | Date de résolution |
|---|---|---|---|---|---|---|
| O-01 | _—_ | _à compléter_ | | | | |

---

## 7. Registre des risques

Suivi vivant des risques du [pilotage §4](pilotage-soutenance.md#4-risques-et-arbitrages).
Chaque risque : probabilité (F/M/É), impact (F/M/É), responsable, mesure préventive, plan de secours.

| # | Risque | Prob. | Impact | Responsable | Mesure préventive | Plan de secours | Statut |
|---|---|---|---|---|---|---|---|
| R-01 | Trois stacks difficiles à intégrer | M | É | _—_ | Contrats OpenAPI/AsyncAPI définis tôt | Réduire au parcours nominal minimal | Ouvert |
| R-02 | Minikube trop lourd | M | M | _—_ | Limites de ressources, répétition sur la machine finale | Réduire le nombre de pods, captures de secours | Ouvert |
| R-03 | Stripe indisponible | M | M | _—_ | Provider Mock local | Bascule Mock en configuration | Ouvert |
| R-04 | Mailjet indisponible | M | F | _—_ | Bonus non bloquant, provider simulé | Retirer la démo Mailjet | Ouvert |
| R-05 | GPS ou carte indisponible | F | M | _—_ | Itinéraire et positions simulés | Rejouer un jeu de positions enregistré | Ouvert |
| R-06 | Saga ou RabbitMQ instable | M | É | _—_ | Scénario nominal minimal, tests d'idempotence | Rejouer manuellement les événements | Ouvert |
| R-07 | Application mobile non prête | M | É | _—_ | Priorité haute, validation sur appareil tôt | Émulateur de secours, captures vidéo | Ouvert |
| R-08 | Pipeline trop longue | M | M | _—_ | La lancer au début de la soutenance | Montrer un run précédent réussi | Ouvert |
| R-09 | Démonstration réseau instable | M | É | _—_ | Données et providers locaux de secours | Vidéo/captures de secours | Ouvert |

---

## 7 bis. Dettes et limites acceptées

Ce que le POC fait, en le sachant, moins bien qu'il ne le devrait. Une dette est déjà là : un chemin, un nom ou une valeur écrits à plusieurs endroits faute de pouvoir faire autrement (`.claude/rules/single-source-of-truth.md`). Une limite est un manque accepté au moment d'une décision. Ni l'une ni l'autre ne devient un ticket Jira ; ce qui peut arriver est un risque et va au §7. À relire avec le registre des risques à chaque rétrospective.

| # | Type | Description | Pourquoi on l'accepte | Si on ne fait rien | Ce qui la supprimerait | Notée le | Statut |
|---|---|---|---|---|---|---|---|
| DL-01 | Dette | Les noms des fichiers de secrets (`.env`, `.env.*`, `*.env`, `*.pem`, `*.key`) sont écrits dans `.gitignore` et dans les règles `deny` de `.claude/settings.json` | Pour Claude Code, le `.gitignore` ne cache un fichier que dans le sélecteur `@` ; seule une règle `deny` bloque sa lecture ([recherche](recherches/claude-code-shared-settings.md)) | Un nom ajouté au seul `.gitignore` reste lisible par Claude | Un réglage de Claude Code qui reprend le `.gitignore` | 2026-12-13 | Ouverte |
| DL-02 | Dette | `.claude/rules/poc-rules.md` résume des règles de `docs/cadrage-poc.md` et `docs/architecture-technique.md` | Claude doit avoir ces règles en tête dès le démarrage : un fichier de `.claude/rules/` se charge au lancement, pas `docs/` | Une règle changée dans `docs/` et pas dans le résumé : Claude suit l'ancienne | Rien de connu ; en attendant, relire `poc-rules.md` quand ces deux documents changent | 2026-12-12 | Ouverte |
| DL-03 | Limite | La recette de `dev` (D-10) se fait sur le poste du membre qui teste : il n'y a pas d'environnement de recette partagé | Le POC tourne sans cloud (`.claude/rules/poc-rules.md`) | Un résultat de recette dépend du poste : « ça marche chez moi » | L'environnement de recette de D-11, une fois GF-64 et GF-65 faits | 2026-12-13 | Ouverte |
| DL-04 | Dette | La répartition du travail (D-01, D-03, D-06 et D-07, §5) est écrite aussi dans le tableau de l'équipe (§1), dans le cadrage (tableau §3.1, synthèse §7.2, lignes « Resp. » des Epics et stack des Stories), dans le tableau des Epics du pilotage (§1), dans celui des composants de l'architecture (§1) et dans le lot du développeur Spring Boot du plan de réalisation (§1) | Ces listes et ces tableaux disent qui fait quoi, et se lisent sans ouvrir le livret | Une répartition changée ici et pas dans ces endroits : ils donnent l'ancien responsable | Rien de connu ; en attendant, relire ces endroits quand une de ces décisions change | 2026-12-18 | Ouverte |
| DL-05 | Limite | Le chemin de la règle d'or de lisibilité, rangée dans le plugin `code`, est écrit dans le `CLAUDE.md` de la racine (import `@`) | Un import `@` n'accepte pas de variable, et la règle doit vivre dans le plugin `code` ([décision du 19/12](consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)) | Le fichier déplacé ou renommé dans le plugin : la règle n'est plus chargée tant que l'import n'est pas corrigé | Un moyen de charger la règle depuis le plugin lui-même, sans chemin dans le `CLAUDE.md` | 2026-12-19 | Ouverte |
| DL-06 | Limite | Les rulesets de `.github/rulesets/` (pour `dev`, `main` et les tags `v*`) ne s'appliquent pas : sur un dépôt privé, rulesets, protection de branche et `CODEOWNERS` demandent l'offre Pro, Team ou Enterprise, et l'organisation est sur l'offre Free ([recherche](recherches/github-free-branch-protection.md)) | Projet pédagogique : les rulesets, créés sur GitHub comme si l'offre les appliquait, montrent la protection visée ; le dépôt reste privé et sur l'offre gratuite ([décision du 20/12](consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)) | Une PR se fusionne avec un contrôle rouge et sans relecture ; une branche peut être réécrite par un force-push, et `main` supprimée ; si l'offre changeait, la revue obligatoire bloquerait toute PR tant qu'aucun autre membre n'approuve | Un dépôt public, ou l'offre Pro, Team ou Enterprise | 2026-12-20 | Levée le 2026-12-25 : le dépôt est public ([décision](consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)) |
| DL-07 | Dette | Les chemins de trois scripts d'`infra/minikube/` (`start-cluster.sh`, `deploy-goodfood.sh`, `cluster-settings.sh`) et celui de `infra/startup-checks.sh` sont écrits dans `.github/workflows/cd.yml` et `ci.yml`, dans ces scripts eux-mêmes et dans `infra/jenkins/start-jenkins.sh`, dans les README d'`infra/minikube/` et d'`infra/data/`, et dans `docs/ci-cd.md`. Le script du jeton de démonstration (`infra/keycloak/print-demo-token.sh`) en charge deux par leur chemin ; le sien est écrit dans `infra/keycloak/README.md` et `docs/login-and-gateway-demo.md`, et les deux commandes de lancement le sont aussi dans le `README.md` de la racine. Le test de charge (`tests/performance/run-lunch-peak.sh`) charge deux de ces fichiers par leur chemin ; le sien est écrit dans `cd.yml`, dans son README, dans celui d'`infra/minikube/` et dans `docs/schemas/kubernetes-components.md`, et celui de ses résultats dans `cd.yml` et `.gitignore`. Le test de parcours complet (`tests/end-to-end/run.sh`) charge ces deux mêmes fichiers et `tests/demo-orders.sh`, et lance le script du jeton ; son chemin est écrit dans `cd.yml`, dans son README et dans `docs/cadrage-poc.md`. Les deux scripts d'`infra/monitoring/` sont dans `ci.yml` et `cd.yml`, dans `deploy-goodfood.sh` et dans leur README ; `infra/helm-release.sh`, dans les deux scripts qui installent avec Helm | Une étape `run:`, un `source` et la commande d'un README doivent nommer le fichier qu'ils lancent ; les valeurs du cluster, elles, ne sont écrites que dans `cluster-settings.sh` | Un fichier renommé ou déplacé fait échouer la CI ou la CD au run suivant, et les README donnent une commande fausse | Rien de connu | 2026-12-22 | Ouverte |
| DL-26 | Limite | Aucun outil ne suit la comparaison de RabbitMQ et de Kafka (`tests/comparisons/broker/`) : la CI ne la construit pas (`.github/scripts/detect-modules.sh`) et Dependabot n'y propose pas les nouvelles versions (`.github/dependabot.yml`). Les alertes de sécurité de Dependabot sont actives ([ci-cd](ci-cd.md)), mais GitHub ne lit que les paquets écrits dans le `pom.xml`, la plupart sans leur version ([recherche](recherches/ci-scanner-actions.md)). La comparaison recopie aussi deux valeurs d'Order : 3 nouveaux essais, et RabbitMQ 4 | Elle sert une fois, pour la démonstration (D-32) | Une faille `HIGH` ou `CRITICAL` qui a un correctif : Trivy bloque les PR de tous (`.github/workflows/security.yml`) tant qu'un membre n'a pas monté la version à la main. Une de ces deux valeurs changée dans Order : la comparaison ne montre plus nos réglages | Retirer le dossier après la soutenance | 2026-12-23 | Ouverte |
| DL-30 | Limite | Le compte d'un service est administrateur de sa propre instance PostgreSQL, jamais de celle des autres (D-35) | L'image officielle donne ce droit au compte qu'elle crée. Avec une seule base par instance, il n'ouvre rien de plus que les données du service ([recherche](recherches/postgresql-rabbitmq-minikube.md)) | Une faille dans un service donne tous les droits sur sa base et sur les réglages de son serveur | Un second compte sans ce droit, créé par un script au démarrage de la base | 2026-12-23 | Ouverte |
| DL-31 | Limite | Une migration ratée arrête la mise à jour de tous les services | Les services forment une seule release (D-35), et Helm attend toutes les migrations avant de remplacer un pod | Un service dont la migration échoue bloque la livraison des autres ; les anciens pods continuent de répondre | Une release par service | 2026-12-23 | Ouverte |
| DL-32 | Dette | Des noms du cluster sont écrits à plusieurs endroits. Le Secret de chaque base (`catalog-db`, `order-db`, `payment-db`, `saga-db`) et de chaque compte RabbitMQ (`order-rabbitmq`, `payment-rabbitmq`, `notification-rabbitmq`, `saga-rabbitmq`), et le nom de leurs clés : dans `infra/data` et dans le chart du service. `catalog-redis` et sa clé `connection-string` : pareil ; son nom, aussi dans les README d'`infra/data/`, d'`infra/helm/` et d'`infra/minikube/`. Le compte `catalog` de Redis : dans `infra/data/values.yaml` et dans une commande du README d'`infra/data/`. `notification-mailjet` et ses quatre clés : dans `infra/minikube/deploy-goodfood.sh`, qui le crée, et dans le chart de Notification Service ; son nom, aussi dans `infra/minikube/README.md` et `infra/helm/README.md`. L'option qui demande de vrais e-mails, `notification-service.email.provider` : dans ce chart, dans `deploy-goodfood.sh`, qui la cherche pour réclamer ces valeurs, et dans `infra/minikube/README.md`. `payment-stripe` et ses clés `api-key` et `webhook-secret` : dans `deploy-goodfood.sh`, qui le crée, et dans le chart de Payment ; son nom, aussi dans `infra/minikube/README.md`. L'option qui demande Stripe, `payment-service.payment.provider` : dans ces trois mêmes endroits. Les titres « Envoyer de vrais e-mails » et « Payer avec Stripe » : dans `infra/minikube/README.md`, dans les messages de `deploy-goodfood.sh` et dans les valeurs des charts. Les débuts d'une clé de test Stripe (`sk_test_`, `rk_test_`) : dans `deploy-goodfood.sh` et dans le code de Payment (`stripe_provider.py`). Ceux de Keycloak, `keycloak-admin`, `keycloak-demo-users` et `keycloak-signing-key`, et le nom de leurs clés : dans `infra/minikube/deploy-goodfood.sh`, qui les crée, dans le chart de Keycloak et dans `infra/keycloak/README.md` ; `keycloak-demo-users`, aussi dans le test de charge (`tests/performance/run-lunch-peak.sh`) et dans le script du jeton de démonstration (`infra/keycloak/print-demo-token.sh`), qui écrit également `PUBLIC_URL`, `WEB_ORIGIN` et le client `goodfood-web`. Ce test écrit également le nom des sept charts qu'il contrôle, et celui des variables `NOTIFICATION_PROVIDER`, `PAYMENT_PROVIDER`, `PUBLIC_URL` et `WEB_ORIGIN`, qui sont dans leurs charts ; les bases `order-db` et `payment-db`, qui sont dans `infra/data`, et ce qu'il y lit, qui est dans le code d'Order et de Payment : les tables `orders` (`id`, `status`, `created_at`) et `payments` (`order_id`, `status`, `provider`, `created_at`), les statuts `PENDING_PAYMENT`, `CANCELLED` et `AUTHORIZED`, et le fournisseur `mock` ; son attente des paiements, 120 s, calculée sur les délais de la Saga (D-28, `SagaTimeouts.cs`) ; dans `lunch-peak.js`, le client `goodfood-web` et le compte `demo-client`, qui viennent du realm de Keycloak, et la limite de 100 € du Mock de Payment. Le test de parcours complet répète à son tour : dans `tests/end-to-end/run.sh`, le nom des charts qu'il contrôle, `PUBLIC_URL`, `PAYMENT_PROVIDER`, `NOTIFICATION_PROVIDER`, le compte `demo-client` et deux textes de journaux, « E-mail simulé » (Notification) et `: DECLINED (` (Payment) ; dans `tests/demo-orders.sh`, cette même limite de 100 € et les 20 plats au plus d'une ligne de commande, qui sont dans Order (`OrderRules.cs`). Le Service de la gateway, `spring-cloud-gateway` : dans `infra/minikube/cluster-settings.sh` et dans son chart. La release `goodfood` : dans `infra/minikube/cluster-settings.sh` et dans l'adresse de Catalog (`infra/helm/values.yaml`). Les files et les échanges d'Order : dans son contrat et son code (DL-14, PR #36), et dans les droits de son compte RabbitMQ (`infra/data/values.yaml`) ; ceux de Payment, de Notification et de la Saga aussi. Dans `deploy-goodfood.sh` et dans un README : le Secret `ghcr-pull`, le pod `rabbitmq-0` (nommé par le chart `infra/data`), le compte `admin` de RabbitMQ (`infra/data/values.yaml`) et les mots qui repèrent un refus de RabbitMQ dans son journal. Dans le tableau de Grafana et les alertes (`infra/monitoring/`) : les noms de quatre services, ceux des routes de la gateway, le début `goodfood-` des pods et les noms des mesures, qui sont dans le code de chaque service | Un fichier de valeurs de Helm n'accepte pas de variable, et les bases et les services sont deux charts séparés (D-35). Une commande de README doit pouvoir se copier telle quelle | Un nom changé à un seul endroit : le pod attend un Secret qui n'existe pas (pour `catalog-redis`, qui est facultatif, Catalog démarre sans cache et sans erreur), Order ne joint plus Catalog, RabbitMQ refuse la file, le script ne trouve plus RabbitMQ, le test de charge ou celui du parcours complet refuse de partir, ou passe au rouge, ou passe au rouge et la CD échoue, une tuile du tableau reste sur « Pas mesuré », ou un README donne une commande fausse | Rien de simple ; changer tous les endroits ensemble | 2026-12-23 | Ouverte |
| DL-33 | Limite | RabbitMQ n'a qu'un pod, et aucune file n'est créée d'avance (D-37) | Un poste n'a qu'un nœud. Chaque service déclare ses propres files : écrites aussi ailleurs, leurs réglages finiraient par se contredire, et RabbitMQ refuserait le service | Pendant que ce pod est remplacé, aucun message ne circule ; Order garde les siens dans sa base. Un message publié avant le premier démarrage du service qui doit le lire est perdu. Le script l'évite sur un cluster neuf : il ne finit que quand chaque file a son lecteur. Restent deux cas : une adresse ouverte à la main avant la fin du script, et un service ajouté à un cluster qui prend déjà des commandes | Plusieurs nœuds, et des files déclarées d'avance une fois les contrats figés (GF-70) | 2026-12-23 | Ouverte |
| DL-45 | Limite | Notification garde en mémoire les messages déjà traités : après un redémarrage, un message qui revient est traité une deuxième fois. Mailjet reçoit alors deux fois le même e-mail ; pareil s'il met plus de 10 s à répondre, ou si on rejoue un message à la main. Il ne doit envoyer que le premier : chaque e-mail porte l'`eventId` comme nom de campagne, et `DeduplicateCampaign` interdit d'envoyer deux fois la même campagne à la même personne. Lu dans sa documentation ; à prouver au premier vrai envoi : il refuse un second e-mail de même `CustomCampaign` quelques secondes après le premier | « Quelque chose qu'on peut accepter effectivement en email, c'est pas très grave » (D-45). La démonstration « pas de doublon après un redémarrage » (GF-81) se fait sur Order, qui note ses messages dans sa base | Si la protection de Mailjet ne marche pas : un ou plusieurs e-mails en trop ; la commande et le paiement ne bougent pas | Une base pour les `eventId`, à prendre s'il faut plusieurs pods : elle règle le redémarrage, pas les deux autres cas | 2026-12-23 | Ouverte |
| DL-48 | Limite | Les e-mails de tous les clients arrivent à la même adresse de démonstration (D-47) | Le message d'Order ne porte pas l'adresse e-mail du client, et le POC n'a que des comptes de démonstration | Un vrai client ne recevrait rien | GF-101 : un compte créé pendant la démonstration reçoit l'e-mail à son adresse | 2026-12-23 | Ouverte |
| DL-49 | Dette | Les versions de Java, de Spring Boot, de SpotBugs et de JaCoCo, et le réglage de ces deux outils, sont écrits dans deux `pom.xml` : celui de la gateway et celui de Notification Service. Les versions de Java et de Spring Boot le sont aussi dans un troisième `pom.xml`, celui de la comparaison des brokers (`tests/comparisons/broker/`, DL-26). La version de Java l'est encore dans le `Dockerfile` de ces trois modules. Notification Service impose aussi sa version d'`org.json`, car celle que le SDK de Mailjet apporte a une faille connue, et garde l'`okhttp` du SDK, une version alpha | Chaque service a son propre fichier de build ([architecture §7](architecture-technique.md#7-organisation-du-repository)) et se construit seul, dans la CI comme dans son image. `okhttp` n'a pas de faille connue au 23/12/2026 | Une version montée dans un module et oubliée dans un autre : une faille corrigée d'un côté reste de l'autre. Une faille grave dans `okhttp` ferait échouer Trivy dans la CI | Un `pom.xml` parent, commun aux modules Java. Pour `org.json` et `okhttp`, un SDK de Mailjet à jour ; d'ici là, imposer une version stable d'`okhttp` si Trivy bloque | 2026-12-23 | Ouverte |
| DL-27 | Limite | Tant que Jenkins (D-08) est allumé sur un poste, un paquet piégé qu'il construit peut atteindre le compte de la personne sur ce PC, avec sa clé SSH et son jeton GitHub : les builds tournent dans un second Docker qui a tous les droits (`privileged`). Sous Linux, si Docker tourne en root, ce paquet deviendrait root : le README de Jenkins demande Docker rootless, le script ne le vérifie pas. Éteindre Jenkins n'annule pas ce qu'un paquet a déjà pris. Jenkins lit aussi le clone du poste grâce à `ALLOW_LOCAL_CHECKOUT`, qui coupe une protection du greffon Git : refuser un dépôt du disque. Même éteint, il garde une copie de toutes les branches du clone, poussées ou non | Les tests ont besoin d'un Docker, et cette façon est la seule essayée qui ne demande aucun réglage propre à chaque PC. Jenkins n'est donc allumé que pour les mesures, la répétition et la démonstration. Lire le clone évite de lui donner un jeton GitHub | Un paquet piégé, entré par une montée de version, peut écrire dans le dépôt de l'équipe au nom de cette personne : GitHub refuse un push direct sur `dev`, mais une PR aux contrôles verts s'y fusionne sans l'accord d'un autre membre ([ci-cd](ci-cd.md#3-protection-de-dev-et-main)) | Jenkins dans une machine virtuelle | 2026-12-23 | Ouverte |
| DL-28 | Dette | La version de Trivy est choisie à deux endroits : dans `infra/jenkins/Dockerfile`, et par l'action `trivy-action` de GitHub Actions. Les options de Gitleaks, et le refus d'une lecture ratée, sont écrits dans `security.yml` et dans `infra/jenkins/Jenkinsfile` ; sa version, pour les deux plateformes, n'est écrite que dans ce `Dockerfile`, depuis GF-107. Le hook local a la sienne, dans `.pre-commit-config.yaml`. Les chemins de `detect-modules.sh`, `build-and-test.sh` et `trivy-blocking.yaml` sont écrits dans les workflows et dans `infra/jenkins/Jenkinsfile`, comme les commandes qui écrivent les `packages.lock.json` avant Trivy (`security.yml`). Le nom du projet (`goodfood-jenkins`) et le port (18080) de `infra/jenkins/compose.yaml` sont recopiés dans `infra/jenkins/README.md` | `trivy-action` choisit elle-même la version de Trivy, et chaque plateforme doit nommer les fichiers qu'elle lance. Les commandes des `packages.lock.json` tiennent en quelques lignes. Une commande ou une adresse donnée dans un README doit être complète | `trivy-action` montée sans le `Dockerfile`, ou une option de Gitleaks changée d'un seul côté : les deux plateformes peuvent rendre un verdict différent sur le même commit. Un fichier déplacé ou une commande changée d'un seul côté : l'autre échoue, ou ne contrôle plus la même chose. Un nom ou un port changé : le README donne une commande ou une adresse fausse | Trivy lancé depuis la même image des deux côtés, sans son action, comme Gitleaks ; rien de connu pour les chemins, le nom et le port | 2026-12-23 | Ouverte |
| DL-09 | Dette | Le délai de Dependabot (14 jours, `cooldown`) est écrit dans chacune des 5 entrées de `.github/dependabot.yml` | La doc des options de Dependabot n'a pas de réglage par défaut commun aux entrées : les groupes multi-écosystèmes réuniraient aussi les mises à jour de plusieurs écosystèmes dans une seule PR, et la doc ne dit pas si Dependabot accepte les ancres YAML ([décision du 20/12](consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)) | Une entrée oubliée quand la valeur change, ou une entrée ajoutée sans délai (par exemple pour Python) : Dependabot y propose une version dès 3 jours, son délai par défaut | Un réglage commun à toutes les entrées dans Dependabot, ou des ancres YAML s'il les accepte | 2026-12-20 | Ouverte |
| DL-40 | Limite | Quand son pod est recréé, Keycloak ne garde que sa clé de signature (D-42). Cette clé est dans le Secret `keycloak-signing-key` : qui le lit peut fabriquer un jeton pour n'importe quel rôle | Un realm changé est repris sans rien effacer à la main, et les jetons déjà donnés restent bons | Chacun se reconnecte une fois après chaque recréation. Une clé lue par quelqu'un ouvre tous les services tant qu'on ne la [change](../infra/keycloak/README.md#la-clé-qui-signe-les-jetons) pas | Une base gardée, où Keycloak range lui-même ses sessions et sa clé | 2026-12-23 | Ouverte |
| DL-41 | Dette | Écrits dans la gateway (`SecurityConfiguration`) et dans le service qui répond : les chemins des missions du livreur et le rôle `COURIER` (Delivery), le chemin des webhooks Stripe (Payment). Le rôle est aussi dans le realm ; tous ces chemins, dans le README de la gateway ; ceux du livreur, dans le [cadrage](cadrage-poc.md) (GF-31) ; celui des webhooks, dans l'architecture (§2) et dans `infra/minikube/README.md` (« Payer avec Stripe ») | La gateway ne peut pas lire ces chemins dans le code des services, écrits en Python | Lecture ajoutée pour le livreur dans Delivery seul : la gateway y laisse passer tout jeton valide, mais Delivery vérifie toujours le rôle. Chemin des webhooks changé d'un seul côté : Stripe reçoit un refus, et un paiement dont la réponse s'est perdue reste en attente. Rôle renommé d'un seul côté : le livreur reçoit `403` | Rien de connu ; les tests d'accès de la gateway (`AccessTest`) nomment chaque chemin | 2026-12-26 | Ouverte |
| DL-42 | Dette | Écrits à plusieurs endroits par la gateway (GF-28, GF-29) : la version de Java (21), dans son `pom.xml`, son `Dockerfile`, son README et l'étape qui installe le JDK, la même dans `ci.yml`, `security.yml` et `sonar.yml` ; le chemin du realm (`/realms/goodfood`), dans son `application.yaml` (trois fois), ses tests et son README, dans le nom que porte `realm-export.json` et dans le README d'`infra/keycloak/`, et chez Catalog et Order dans `env.example`, la classe qui lit les jetons, leurs tests et leur chart, dans le test de charge (`tests/performance/lunch-peak.js`) et dans le script du jeton de démonstration (`infra/keycloak/print-demo-token.sh`) ; les ports 8080 et 8081, dans son `application.yaml`, son `Dockerfile`, son README et son chart ; son nom, `spring-cloud-gateway`, dans son `application.yaml` et dans le realm (l'audience des jetons), dans son chart (son Service), dans `infra/helm/values-cd.yaml`, dans `infra/minikube/cluster-settings.sh`, dans `tests/performance/run-lunch-peak.sh`, dans `tests/end-to-end/run.sh` et dans les README d'`infra/helm/`, d'`infra/keycloak/` et d'`infra/minikube/` ; l'adresse publique (D-41), dans `infra/helm/values.yaml`, dans ces deux derniers README, dans celui de la racine et dans `docs/login-and-gateway-demo.md` ; le nom et le port (8080) de chaque service, dans son chart et dans celui de la gateway ; les ports locaux 8090 (gateway), 8080 (Keycloak) et 5173 (site web), dans son `env.example` et son README, les deux derniers aussi dans ses tests ; le port local de Catalog (5136), dans son `launchSettings.json`, l'`env.example` et le README de la gateway ; le délai laissé à un service (10 s), dans l'`application.yaml` et le README de la gateway, et `tests/demo-orders.sh` en dépend : il attend 12 s ; les règles de l'identifiant de corrélation (nom de l'en-tête, 100 caractères au plus), dans la gateway et dans Order ; la commande qui démarre Keycloak et six de ses neuf variables, dans son chart et dans le test de connexion de la gateway (`LoginThroughGatewayTest`) ; le nom de l'étape `runtime`, dans son `Dockerfile`, dans celui de Notification Service, dans `cd.yml` et dans `docs/ci-cd.md` | Un workflow, un `pom.xml`, un `Dockerfile`, un `application.yaml` et un README ne lisent pas une valeur commune, et deux services de langages différents non plus | Java monté dans le seul `pom.xml` : la CI échoue. Realm renommé d'un seul côté : tous les jetons sont refusés. Port changé d'un seul côté : les commandes du README, ou la route vers Catalog, ne marchent plus en local. Gateway renommée dans le realm ou dans son `application.yaml` seulement : elle refuse tous les jetons ; dans son chart seulement : le script n'affiche plus la commande qui ouvre GoodFood, et la CD ignore sans le dire le CPU réglé pour elle. Service renommé, ou changé de port, dans son seul chart : la gateway répond `503` à sa place. Délai porté à 12 s ou plus dans la gateway seule : le test de parcours complet abandonne avant d'avoir sa réponse. Règle de l'identifiant changée d'un seul côté : les deux journaux ne se suivent plus. Démarrage de Keycloak changé dans son seul chart : le test de connexion passe encore, mais contre un Keycloak réglé autrement que le nôtre. Étape `runtime` renommée d'un seul côté : l'image garde d'anciens correctifs d'Alpine, jusqu'à ce que Trivy la refuse | Pour Java : une étape commune aux trois workflows (action composite). Pour le reste, rien de connu | 2026-12-23 | Ouverte |
| DL-43 | Limite | L'adresse publique (D-41) s'ouvre par une commande qui doit rester lancée, `minikube tunnel` (D-50), en HTTP | Le POC tourne sur un poste, sans nom de domaine. `minikube service` prendrait un port au hasard, alors que cette adresse est écrite dans chaque jeton | Terminal fermé ou cluster arrêté : plus rien ne répond tant qu'on ne la relance pas. Port 8080 déjà pris : elle dit quand même qu'elle a démarré, et l'autre programme répond. Rien n'est chiffré, mais elle n'écoute que sur le poste | Une entrée permanente du cluster (Ingress), avec un nom et un certificat | 2026-12-23 | Ouverte |
| DL-44 | Dette | Les étiquettes et le durcissement des pods (`templates/_helpers.tpl`) sont recopiés dans sept charts : Catalog, Order, Payment, la Saga, Keycloak, la gateway et Notification Service. L'adresse de Keycloak dans le cluster, `http://keycloak:8080`, est écrite dans le chart de Keycloak et dans ceux qui lisent ses clés : Catalog, Order et la gateway. La recette de l'image Java (`Dockerfile` et `.dockerignore`) est recopiée de la gateway à Notification Service. Le HPA (`templates/hpa.yaml`) et ses valeurs (`autoscaling`) sont les mêmes dans deux charts, Catalog et la gateway (GF-68). La pause avant l'arrêt (`shutdownDelaySeconds` et son bloc `lifecycle`) est la même dans quatre charts : Catalog, la gateway, Order et Payment (GF-111). Le même durcissement est écrit cinq fois ailleurs : pour PostgreSQL, RabbitMQ et Redis dans `infra/data`, pour Prometheus et Grafana dans `infra/monitoring`. Suite de DL-12 (PR #34) | Un chart commun obligerait à reprendre ces charts, dont quatre écrits par d'autres membres | Un durcissement corrigé dans un chart, ou un correctif dans un `Dockerfile`, et oublié dans les autres. Le Service de Keycloak renommé : la gateway et les services ne trouvent plus la clé et refusent tous les jetons | Un chart commun, et cette adresse sous `global`, dans `infra/helm/values.yaml` | 2026-12-23 | Ouverte |
| DL-50 | Limite | Les réglages des deux HPA (D-50) ne sont essayés que sur deux routes, la carte d'un restaurant et la création d'une commande : 3 copies de Catalog et 2 de la gateway au plus, 500m de processeur demandés par pod. Et le processeur n'est lu que toutes les 15 s | À leurs limites, ces copies et la base de Catalog demanderaient 6 CPU ; le cluster en a 4. Metrics Server déconseille moins de 15 s entre deux mesures | Une copie n'arrive qu'après une mesure et son propre démarrage : d'ici là, les pods déjà en marche répondent seuls. Dans les essais, la 2e gateway est prête entre 3 s avant et 30 s après le début du pic, le 3e Catalog 31 à 78 s après. Une gateway neuve est lente à ses premières requêtes : pendant une dizaine de secondes, 95 % des réponses arrivent en 180 à 280 ms (en 690 à 1 000 ms avant GF-113). Un Catalog qui vient de démarrer les ralentit davantage au début du pic : jusqu'à 950 ms. Tout cela est mesuré avant le cache de Catalog (D-54) : avec lui, le même pic ne lui demande plus de copie, 324m de processeur au plus pour un seuil à 400m, et l'essai complet finit au rouge pour cette raison (GF-116). Copies au maximum, avec la Saga : deux d'entre elles restent en attente (`Pending`) sur un PC à 4 CPU logiques (calculé : 4 575m demandés pour 4 000m), et un pod peut être arrêté faute de mémoire sur un cluster plus petit que celui par défaut | Rejouer le test de charge (D-52) après chaque changement de réglage, ou quand une autre route devient très demandée | 2026-12-26 | Ouverte |
| DL-51 | Limite | Redis est un seul pod sans disque, installé avec les bases (D-51) : s'il ne démarre pas, le script s'arrête avant les services, alors que Catalog sait s'en passer | Rien ne se perd dans un cache, et une troisième installation serait plus lourde | Un Redis qui ne démarre pas prive tout le monde de GoodFood, pour un cache dont on peut se passer | Une installation à part pour Redis | 2026-12-26 | Ouverte |
| DL-53 | Limite | Les alertes de GoodFood (D-53) ne sortent pas de l'écran : il faut regarder le tableau. L'historique est effacé avec le pod de Prometheus. Ce qu'un pod compte dans les 15 dernières secondes de sa vie est perdu : une alerte peut le manquer. Un service dont Prometheus ne trouve plus aucun pod n'est signalé que pendant 30 minutes. | Personne n'est d'astreinte sur un POC, et des captures gardent les courbes utiles | Un incident arrive pendant que personne ne regarde : il se voit en retard, au pire quand un client se plaint (OBS-1). Une version montée juste avant la soutenance : les courbes repartent de zéro | Un envoi par e-mail ou message (Alertmanager), et un disque pour Prometheus | 2026-12-27 | Ouverte |
| DL-54 | Limite | Aucun contrôle ne cherche les failles des [images prises toutes faites](ci-cd.md#images-prises-toutes-faites) : Trivy ne lit que les images que nous construisons. Le 27/12/2026, il trouve 33 failles graves dans celle de PostgreSQL, dont 1 critique, et 10 dans celle de RabbitMQ, toutes avec un correctif ([compte par image](recherches/ci-scanner-actions.md#suite-du-27122026--les-images-prises-toutes-faites)) | Seul l'éditeur peut corriger son image : un contrôle bloquant serait rouge en permanence ([décision du 27/12](consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)). Le cluster tourne sur un poste, sans adresse publique | Une faille grave sans nouvelle version ne prévient personne. Quand l'éditeur refait son image sous la même étiquette, Dependabot ne propose rien : un cluster neuf prend la nouvelle, un cluster déjà installé garde l'ancienne. L'image de k6, écrite dans `tests/performance/run-lunch-peak.sh`, n'est suivie par aucun outil | Un rapport régulier de Trivy sur ces images, que quelqu'un lit (écarté le 27/12). L'empreinte écrite à côté de l'étiquette (`@sha256:…`), comme dans `infra/jenkins/Dockerfile`, ne règle que les images refaites : Dependabot les propose alors | 2026-12-27 | Ouverte |
| DL-56 | Limite | Le [test de parcours complet](../tests/end-to-end/README.md) s'arrête au paiement : la livraison, les positions et la clôture de la Saga ne sont pas testées après un déploiement (risque APP-7 de la [stratégie de tests](test-strategy.md)) | Delivery n'est pas encore dans `dev` | Une livraison cassée ne met pas la CD au rouge ; le script et le run le disent à chaque fois | La seconde partie de GF-76, une fois Delivery dans `dev` | 2026-12-28 | Ouverte |
| DL-10 | Limite | Catalog et Order Service ne vérifient pas l'audience (`aud`) des JWT : un jeton valide du realm `goodfood`, émis pour un autre client, est accepté s'il porte un rôle admis. Order transmet aussi le jeton du client à Catalog (D-17) | Par défaut, Keycloak ne met pas le service dans `aud`. Décision d'Alexis du 18/12/2026 de ne pas l'exiger pour l'instant. Depuis, le realm met l'audience de chaque service dans les jetons (GF-30), et la gateway vérifie la sienne (GF-29) | Un jeton obtenu pour un autre client du realm donne accès au catalogue et aux commandes de son titulaire, s'il arrive au service sans passer par la gateway | `ValidateAudience` activé dans `Auth/CatalogAuth.cs` et `Auth/OrderAuth.cs`. Le jeton qu'Order transmet à Catalog porte déjà l'audience de Catalog | 2026-12-18 | Ouverte |
| DL-11 | Dette | Les ports de Catalog, Order et la Saga (API ou sondes 8080, gestion 8081) sont écrits dans le `Dockerfile` (`ASPNETCORE_HTTP_PORTS`, `EXPOSE`), dans le code (`CatalogMetrics.DefaultPort`, `OrderMetrics.DefaultPort`, `SagaMetrics.DefaultPort`) et dans `values.yaml` du chart. Celui de Notification Service (8081) l'est dans son `Dockerfile`, son `application.yaml`, son `env.example`, son README et son chart | Le `Dockerfile` n'a pas accès aux values Helm et l'image doit démarrer seule (`docker run`) ; dans Kubernetes, le chart passe les ports au conteneur par variables d'environnement et fait foi | Un port changé dans le chart seulement : `docker run` et les tests utilisent l'ancien | Rien de simple ; changer les trois ensemble | 2026-12-18 | Ouverte |
| DL-12 | Dette | Catalog, Order et la Saga, tous trois en .NET, répètent les mêmes réglages : version du SDK (`global.json`), version de `dotnet-ef` (`dotnet-tools.json`), désactivation de Kerberos pour Npgsql, image PostgreSQL des tests, précision d'un montant (`numeric(14,2)`, Order et Saga), adresse postale (`PostalAddress`, Order et Saga), code RabbitMQ d'Order recopié dans la Saga (`MessageEnvelope`, `RabbitMqOptions`, `RabbitMqConnection`, outbox, inbox `ProcessedMessage`, consommateur avec retry et DLQ), longueur du libellé d'un produit (120), validation des JWT Keycloak (`KeycloakRoles`, configuration de `JwtBearer`), sécurité du document OpenAPI et leurs tests ; métriques, `Dockerfile` et templates du chart Helm (Catalog, Order et la Saga). Order lit aussi la forme de la carte de Catalog (`CatalogMenuItem`), écrite d'après le contrat `apis/openapi/catalog-service.v1.json` | Chaque service se construit seul (CI par module, une base par service) ; une bibliothèque commune ajouterait un paquet à publier pour deux services | Une version montée dans un service et pas dans les autres : plusieurs SDK ou des comportements différents | Un `Directory.Build.props` et un `global.json` à la racine de `services/`, si la CI construit depuis là ; pour la carte, un client généré depuis le contrat | 2026-12-18 | Ouverte |
| DL-13 | Limite | Créer une commande dépend de Catalog en direct (D-17) : si Catalog est arrêté ou lent (plus de 5 s), la création répond `503`. La lecture des commandes n'en dépend pas | Le prix doit venir d'une source sûre au moment de la commande ; une copie des prix dans Order demanderait une synchronisation par événements | Une panne de Catalog bloque toute nouvelle commande ; avec l'HPA, Catalog doit tenir la même charge qu'Order | Une copie locale de la carte tenue à jour par des événements de Catalog, ou des relances bornées sur l'appel | 2026-12-18 | Ouverte |
| DL-14 | Dette | Les noms RabbitMQ d'Order et de la Saga (exchanges, routing keys, files, en-têtes) et le nombre d'essais (3) sont écrits dans `apis/asyncapi/` et recopiés dans le `Messaging/RabbitMqTopology.cs` et les `RabbitMqOptions` de chacun. Pour la Saga, `MessageContractTests` vérifie déjà que chaque routing key du code figure dans `saga-orchestrator.v1.yaml` ; les noms des files et des en-têtes ne sont pas comparés. Notification fait pareil dans `messaging/RabbitMqConfiguration.java` et `NotificationProperties.java` ; son test `OrderEventContractTest` compare les échanges, la file, les trois routing keys et le type d'événement au contrat, mais pas les en-têtes ni le nombre d'essais. Les deux raisons d'annulation (`PAYMENT_FAILED`, `PAYMENT_TIMEOUT`) sont écrites dans la Saga (`SagaCommands.cs`), dans `order-cancelled.v1.schema.json` et dans `OrderCancelledEmail.java` (GF-100) : `OrderCancelledEmailTest` vérifie que chaque raison citée par le contrat a sa phrase dans l'e-mail, si son code contient un tiret bas, mais rien ne compare les raisons de la Saga à celles que cite le contrat | AsyncAPI ne génère pas de code .NET utilisable sans outil de plus ; le contrat doit rester lisible par Django et Spring | Un nom changé dans le contrat et pas dans le code : messages publiés sur une routing key que personne n'écoute. Une raison changée seulement dans la Saga : l'e-mail d'annulation part avec une phrase générale | Un test qui compare les noms du code à `order-service.v1.yaml`, ou un générateur de code AsyncAPI ; pour les raisons, un test de la Saga qui les compare au contrat | 2026-12-18 | Ouverte |
| DL-15 | Dette | Les bornes d'une adresse (rue 200, code postal 4 à 10, ville 100, consignes 200, nom du restaurant 120) et les pays de la franchise (`FR`, `BE`, `LU`) sont écrits dans `apis/events/address.v1.schema.json` et `order-placed.v1.schema.json`, et recopiés dans `OrderLimits` et `PostalAddress.FranchiseCountries` d'Order, puis dans la migration (longueurs des colonnes, contrainte `ck_orders_delivery_address_country`) | Le contrat doit rester lisible par Django et Spring ; Order doit refuser une adresse en `422` avant de publier un message que le contrat refuserait | Une borne élargie dans le contrat seulement : Order refuse des adresses que les autres acceptent ; élargie dans Order seulement : `OrderPlaced` ne respecte plus son schéma (`EventContractTests` le voit) | Un test qui lit les bornes dans le schéma et les compare à `OrderLimits` | 2026-12-23 | Ouverte |
| DL-16 | Limite | Les tables `processed_messages` d'Order et de la Saga (inbox) et les lignes publiées de leurs `outbox_messages` ne sont jamais purgées | Le POC dure quelques semaines et une ligne pèse moins d'un kilo-octet ; une purge demande de choisir combien de temps un doublon peut encore arriver | Les tables grossissent avec le nombre de commandes ; un doublon arrivé après une purge serait traité | Une tâche qui supprime les lignes plus vieilles qu'un délai bien au-delà des nouveaux essais (par exemple 7 jours) | 2026-12-23 | Ouverte |

---

## 8. Évolution du périmètre

Écarts assumés par rapport au PowerPoint initial et au [cadrage](cadrage-poc.md) :
report, ajout ou retrait de fonctionnalités, avec justification.

| Date | Changement | Motif | Décidé par | Impact backlog |
|---|---|---|---|---|
| 2026-12-26 | Redis entre dans le POC, comme cache de Catalog (D-51) | Le cadrage le laissait « à voir », s'il restait du temps ; demandé par Gabriel : « Et pour redis, on va le mettre en place. » | Gabriel | GF-105 (installation), GF-106 (code de Catalog) |

Rappel des limites déjà connues du démonstrateur : pas de Preparation Service
(passage paiement → livraison simplifié), itinéraire simulé, éléments [hors POC](cadrage-poc.md#718-hors-poc-label-hors-poc).

---

## 9. Axes d'amélioration consolidés

Synthèse des actions issues des rétrospectives, pour la conclusion de soutenance.

| # | Axe d'amélioration | Origine (sprint) | Suite donnée |
|---|---|---|---|
| A-01 | _à compléter_ | | |

---

## 10. Annexe — preuves et captures

| Élément | Emplacement / lien | Mise à jour |
|---|---|---|
| Captures du backlog Jira (par sprint) | _à compléter_ | |
| Burndown / vélocité | _à compléter_ | |
| Historique Git et Pull Requests | dépôt GitHub | continue |
| Résultats Sonar / scans sécurité | onglets GitHub Actions & SonarCloud | continue |
| HPA avant, pendant et après le pic de charge : sortie de `kubectl` et courbes de k6 | [captures/autoscaling](captures/autoscaling/) ; mesures : [kubernetes-autoscaling.md](recherches/kubernetes-autoscaling.md#combien-de-copies) | 2026-12-26 |
| Tableau de bord Grafana, pendant le pic de charge et avec une alerte provoquée | [captures/monitoring](captures/monitoring/) ; mesures : [prometheus-grafana-minikube.md](recherches/prometheus-grafana-minikube.md) | 2026-12-27 |
| Comparaison de RabbitMQ et de Kafka : programme, résultats, conclusion | [tests/comparisons/broker](../tests/comparisons/broker/README.md) | 2026-12-23 |
| Comparaison de GitHub Actions et de Jenkins : mesures, avantages, inconvénients, limites | [ci-cd.md](ci-cd.md#la-comparaison) ; captures : [captures/ci-cd](captures/ci-cd/) | 2026-12-25 |
| Vidéo / captures de secours | _à compléter_ | |
