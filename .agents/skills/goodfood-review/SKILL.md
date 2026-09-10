---
name: goodfood-review
description: Relire un diff, une PR ou un module GoodFood avec une revue pédagogique des défauts métier, contrats, autorisations et tests. Utiliser pour une demande de revue, pas pour implémenter automatiquement une fonctionnalité.
---

# Revue pédagogique GoodFood

## Périmètre

Lire le `AGENTS.md` racine, les consignes du module et les documents actuels
utiles de `docs/`. Ils priment sur `Ancienne_Archi/`.
Une demande de revue reste en lecture seule, y compris dans Claude Code.
Si des corrections sont explicitement demandées, appliquer le profil de l'outil.

Identifier le périmètre réel : diff local, commits ou PR. En l'absence d'une
cible claire, demander laquelle relire. Ne pas supposer une branche de base,
une clé Jira ou un accès au dépôt distant. Pour un diff local, examiner les
changements indexés, non indexés et les fichiers nouveaux pertinents sans les
ajouter à Git. Ne pas effacer les modifications des autres membres.

## Revue

- Lire le code environnant et le contrat avant de conclure. Distinguer un défaut
  introduit par le diff d'une limite préexistante du squelette.
- Vérifier les risques concernés, sans appliquer toute la liste à chaque fichier :
  calcul et snapshot de commande ; autorisation sur la ressource en plus du JWT ;
  isolation des bases ; idempotence RabbitMQ et paiement ; transitions de Saga,
  retries bornés et intervention manuelle ; concurrence d'acceptation de livraison ;
  confidentialité du suivi GPS ; cohérence OpenAPI/AsyncAPI et consommateurs.
- Pour CI/infra : distinguer contrôle exécuté, ignoré, matrice vide et résultat
  démontré. Ne pas assimiler configuration Sonar et Quality Gate réussi.
- Relier les tests aux comportements à prouver. N'inventer ni script, ni seuil,
  ni résultat. Exécuter seulement les contrôles pertinents disponibles et permis
  par la demande ; annoncer leurs effets si ce sont des opérations avec état.
- Une stack ou règle métier encore indécise est une question à poser, pas un
  défaut établi ni une occasion de choisir à la place de l'équipe.

## Restitution

Présenter d'abord les défauts établis, par impact. Pour chacun : emplacement
précis, scénario déclencheur, conséquence, raison technique et piste de correction.
Éviter les remarques de style déjà couvertes par les outils du dépôt.

Séparer les questions et risques non vérifiés des défauts avérés. Si aucun défaut
n'est établi, le dire avec les limites de la revue ; ne pas certifier le module.
Donner les contrôles réellement exécutés et ceux qui manquent. Proposer un point
de compréhension lié au changement. La revue IA ne remplace pas l'approbation
humaine et n'autorise ni merge, ni publication, ni passage automatique à `Done`.
