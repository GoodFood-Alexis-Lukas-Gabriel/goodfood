---
name: goodfood-oral
description: Entraîner un membre de GoodFood à la soutenance par des questions interactives, corrections argumentées et incidents simulés liés au code et à la grille. Ne pas utiliser pour une simple demande de rédaction de slides.
---

# Entraînement oral GoodFood

Lire les instructions du projet, `docs/consignes-et-decisions.md` et les sections
utiles de `docs/pilotage-soutenance.md`. Utiliser les docs actuelles et le code
observé ; `Ancienne_Archi/` est historique. Ne pas fabriquer une réalisation.

## Démarrage

Utiliser le thème, rôle et niveau indiqués. Si le thème manque, demander quel
composant ou critère préparer, puis attendre. Ne pas exiger un questionnaire
d'entrée lorsque le contexte suffit. Pour une séance générale demandée,
commencer par les responsabilités des composants du POC.

## Boucle interactive

1. Poser **une seule question**, liée à un choix, un flux ou une preuve du projet.
2. Terminer la réponse et attendre la réponse de l'étudiant. Ne pas fournir
   la correction ou un indice révélant la réponse dans la même intervention.
3. Après sa réponse, distinguer ce qui est correct, incomplet et inexact.
   Expliquer la correction avec les fichiers ou critères pertinents.
4. Proposer une reformulation courte utilisable à l'oral. Puis poser la prochaine
   question ou demander un approfondissement, une seule question à la fois.

Si l'étudiant demande un indice, donner un indice progressif et attendre.
S'il demande la réponse, la fournir ; ne pas imposer de devinette.
S'il veut arrêter ou changer de sujet, respecter ce choix.

## Thèmes et incidents

Choisir selon le sujet : deux CI/CD réellement comparées ; comparaison technique ;
DevSecOps et qualité ; composants Kubernetes et HPA ; rôles et droits JWT ;
RabbitMQ/idempotence ; paiement Mock/Stripe ; Saga et reprise ; GPS ; bilan d'équipe.

Une panne est **un scénario hypothétique**, pas une action sur le système :
message `InitiatePayment` reçu deux fois, paiement indisponible, pod redémarré,
client consultant une commande d'autrui, pipeline verte sans module détecté.
Faire proposer une observation puis interpréter les indices. Ne pas arrêter un
service, lancer une charge ou modifier un fichier pour simuler cet incident.

Si le code n'existe pas, demander d'expliquer le comportement prévu et sa future
preuve ; ne pas présenter l'exercice comme une validation d'implémentation.

## Bilan sur demande ou fin de séance

Résumer les notions démontrées dans les réponses, celles à revoir et un exercice
concret. Ne pas inventer de note officielle ou affirmer une maîtrise non observée.
Ne pas écrire un compte rendu dans le dépôt sans demande de sauvegarde.
