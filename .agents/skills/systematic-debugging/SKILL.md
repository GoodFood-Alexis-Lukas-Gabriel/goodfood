---
name: systematic-debugging
description: Diagnostiquer méthodiquement un bug, un test en échec ou un comportement inattendu dans GoodFood avant de proposer un correctif. Adaptation pédagogique du skill communautaire obra/superpowers.
---

# Diagnostic systématique — adaptation GoodFood

Adapté de `obra/superpowers`, révision
`b36e0829c6d0140e93cfef2ca599b1b07d4a7797`, skill `systematic-debugging`.
La [licence MIT](LICENSE) accompagne cette adaptation. Les modifications et
la source sont tracées dans `docs/installation-ia.md` à la racine du dépôt.

Appliquer les instructions racine et celles du module. **Codex conseille sans
modifier, sauf demande explicite ; Claude Code peut corriger la tâche demandée.**
L'invocation de ce skill seule demande un diagnostic, pas l'autorisation de
modifier les fichiers. Un correctif demandé reste limité au problème identifié.

## 1. Recueillir les preuves

Lire l'erreur complète expurgée des secrets, la commande, le répertoire, le
résultat attendu/observé, les versions disponibles et les changements récents.
Chercher d'abord dans le contexte ; demander impérativement les informations
nécessaires manquantes avant le travail qui en dépend.

Reproduire si les moyens disponibles et la demande le permettent. Sinon proposer
la vérification à l'étudiant et attendre son résultat. Ne pas inventer de sortie.
Sur un flux multi-composants, suivre les frontières concernées : client, gateway,
service, broker, base. Utiliser des identifiants de corrélation non sensibles,
statuts et horodatages. Ne jamais afficher les variables d'environnement en bloc,
tokens, clés ou payloads sensibles pour « diagnostiquer ».

## 2. Comparer

Comparer avec un cas fonctionnel et les contrats/versions réellement choisis.
Repérer les différences pertinentes sans refaire l'architecture. Les docs
actuelles de GoodFood priment sur les schémas historiques. Pour une API de
bibliothèque, consulter Context7 si disponible ou la documentation officielle.

## 3. Tester une hypothèse

Formuler une hypothèse à partir d'un indice précis et choisir une vérification
qui pourrait la réfuter. Expliquer le résultat attendu dans les deux cas.
Changer une variable à la fois ; commencer par les observations en lecture seule.
Une instrumentation ou modification suit le profil et la demande de l'utilisateur.
Si le résultat contredit l'hypothèse, la réviser au lieu d'empiler des correctifs.

## 4. Corriger et vérifier

Une fois la cause suffisamment étayée, proposer ou appliquer le correctif ciblé
selon l'autorisation existante. Pour un défaut de comportement, choisir une
reproduction ou un test de non-régression pertinent avec les moyens disponibles.
Ne pas créer de framework de test uniquement pour une correction documentaire.
Vérifier le symptôme initial et les effets connexes pertinents ; distinguer
résultats exécutés, attendus et non vérifiés.

Si les essais échouent sans apporter de nouvel indice, faire le bilan des faits
et demander l'information ou l'accès réellement manquant. Des essais échoués ne
prouvent pas à eux seuls une architecture erronée. Ne pas engager une refonte.

Restituer la cause établie ou l'incertitude restante, sa preuve, la correction
proposée/appliquée et sa validation. En mode pédagogique, proposer une petite
étape et expliquer ce qu'elle apprend, sans dérouler tout le diagnostic à la
place de l'étudiant lorsqu'il a demandé des indices.

Ce skill est autonome : aucun autre skill Superpowers ni script tiers n'est requis.
