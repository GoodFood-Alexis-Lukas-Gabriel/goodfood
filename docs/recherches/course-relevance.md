# Cours pas encore lus : intérêt pour le POC et la soutenance

## Question

Date : 2026-12-16. Les cours présents sur le second poste, qu'aucune note de ce dossier n'avait lus, peuvent-ils servir au POC ou à la soutenance ? Ont déjà leur note : DevSecOps (`devsecops.md`), Kubernetes (`kubernetes.md`), gestion de projet (`risk-management.md`, `lessons-learned.md`, `debt-and-limits-registers.md`), stratégie de tests (`test-strategy.md`).

## Réponse

### Intérêt moyen
- **Architecture logicielle** (bloc 1) :
  - `Event-Driven Architecture.pdf` p. 15-16 : passer par un broker plutôt que par un appel direct (découplage, moins de perte de messages) ;
  - p. 27 : le broker et la gateway sont des points de défaillance uniques, à mettre dans l'analyse de risques ;
  - p. 97-99 : ACK manuel ou automatique, NACK et remise en file, ce qui appuie la règle des consommateurs idempotents ;
  - DDD p. 24 : paiement et authentification sont des sous-domaines « generic », ce qui justifie de prendre Stripe et Keycloak plutôt que du sur-mesure ;
  - Example Mapping (PDF Event Storming, p. 28-34) : une méthode pour écrire les critères d'acceptation.
  - **Attention** : la p. 77 dit « Kafka est basé sur le protocole MQTT ». C'est probablement faux (`DÉDUIT`) : ne pas le reprendre dans la comparaison RabbitMQ / Kafka.
- **Architecture Cloud Native** (PDF, TP2, TP4, TP5) :
  - p. 15 : les trois piliers de l'observabilité (métriques, logs, traces) ;
  - p. 23 : un scénario de résilience transposable à RabbitMQ (arrêter le consommateur, envoyer des messages, le relancer) ;
  - p. 26 : la Saga avec compensation, conforme à `docs/architecture-technique.md` ;
  - p. 45 : une matrice de décision (problème résolu, complexité ajoutée, alternatives), utile pour les deux comparaisons ;
  - TP2 : avec la stack de monitoring, prévoir `minikube start --cpus=4 --memory=8192`, à comparer au `4096` de `kubernetes.md`. Une métrique HTTP n'est pas collectée tant qu'un ServiceMonitor ne la déclare pas.
- **Terraform** (PDF seulement, non prévu dans le POC) :
  - p. 56 : le HPA demande des requests CPU sur le Deployment ;
  - p. 39 : Trivy scanne aussi le code d'infrastructure.
- **Éloquence** (PDF) : utile pour le critère « présentation fluide ». Il donne une préparation en 6 questions (message, public, objectif en 15 mots, conditions techniques) et des astuces contre le trac, par exemple arriver tôt et tester la démo. Les deux fichiers texte du dossier sont un exercice personnel, sans lien avec le POC.

### Intérêt faible
- TP4 Istio : une courte démo de mTLS strict, où un pod hors du mesh est refusé.
- TP5 Knative : un texte qui compare le HPA à Knative.
- NoSQL et MongoDB : imbriquer ou référencer les données, et l'index TTL pour purger les positions du livreur (Partie 2, p. 57 et 61).
- Cloud, Grand Oral, Pensée critique.
- CyberSecu OSINT : des listes de contre-mesures (p. 18, 30) réutilisables dans un plan de remédiation.

### Intérêt nul
- `BLOC_3/Individuel/` : évaluation individuelle sur un autre cas (Collector.shop), hors de ce projet (Gabriel, 2026-12-16 : « c'est un autre projet pas celui ci ») ;
- CyberSecu, installation du lab ;
- Anglais (projet vidéo) ;
- `TP_VAULT2`, déjà couvert par `kubernetes.md` ;
- Gestion de projet (étude de cas bancaire) ;
- IA (notebooks) ;
- Big Data, Pilotage, Power BI.

## Sources
Cours (relatifs au dossier de cours) :
- `BLOC_1/Cours/Architecture Logiciel/` (6 PDF), `Terraform/` (PDF), `Cloud/`, `NoSQL/` : lus par la table des matières et par pages ciblées.
- `Architecture Cloud Native/` (PDF et README des TP2, TP4 et TP5), `Grand Oral/`, `BLOC_3/Cours/Eloquence/`, `BLOC_3/CyberSecu/` (les 2 PDF) : lecture partielle.

Dépôt : recherche de mots dans `docs/`.

## Limites
- La plupart des PDF n'ont été lus que par leur plan et des pages ciblées. Rien n'a été exécuté (aucun TP, script ni VM).
- On ne sait pas quels cours se trouvaient sur le premier poste. Le tri part des sources citées par les notes déjà écrites.

## Pourra resservir pour
- la comparaison RabbitMQ / Kafka et l'analyse de risques (points de défaillance uniques) ;
- l'observabilité (dashboards, EP-12) ;
- la démo du HPA (requests CPU, mémoire de Minikube) ;
- le modèle de données de Delivery ;
- la préparation de la soutenance.
