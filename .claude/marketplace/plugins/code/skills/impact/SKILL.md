---
name: impact
description: Utiliser quand un changement prévu doit être vérifié pour ses effets de bord avant de coder - composants ou endpoints partagés par plusieurs appelants, valeurs par défaut, contrats ou codes d'erreur changés, données en base ou schéma modifiés, authentification ou session, ou pour décider ce qu'il faut tester et valider.
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**)
metadata:
  version: 0.1.1
  sources: "ECC (affaan-m/everything-claude-code) verification-loop (catégories de vérification) ; levnikolaevich/claude-code-skills ln-26-architecture-migration-planner (inventaire, compatibilité, sûreté des données, retour arrière, observabilité). Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Voir les effets d'un changement

## But
Trouver ce que le changement touche au-delà de sa cible et ce qui peut casser. Puis nommer le plus petit ensemble de contrôles qui prouve que rien n'a cassé.

**Principe :** chaque effet remonte à un appelant, un contrat ou des données qu'on peut montrer. Tout le reste est un défaut à côté.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer).
**ENTRÉE :** ce que tu lis dans le code : les composants que le changement touche et leurs appelants. L'étape 2 les cherche.

## Étapes
1. **Niveau de portée.** Nommer la plus grande chose qui doit changer ou être redéployée : fonctionnalité · module · application · système distribué.
2. **Qui subit les effets.** Lister tout ce que le changement modifie pour quelqu'un d'autre : un élément changé (composant, fonction, endpoint, valeur par défaut d'une prop, code d'erreur ou de statut, schéma, clé de configuration, événement) et ce que les autres peuvent maintenant observer (une valeur rendue ou un ensemble de lignes, les valeurs possibles d'un champ, « absent » compris, un état, une erreur). Pour chacun, trouver chaque lecteur (appelants dans le dépôt, autres modules de l'espace de travail, clients externes), le citer, le confronter à son contrat (types déclarés, valeur nulle possible ou non, comportement documenté) et noter le risque qu'il court.

   Quand une recherche ne rend rien, dire ce qui a été cherché. Pas de résultat ne veut pas dire pas d'usage. Un autre dépôt de l'espace de travail est `NON VÉRIFIÉ` tant qu'il n'est pas lu : le lire quand un effet en dépend. Du code hors de portée (appli mobile, client externe) est `INCONNU`, avec qui peut répondre.

   Quand le changement introduit une règle qui doit tenir à plusieurs endroits (un état qui bloque des actions, une permission, une validation), lister d'abord les endroits où elle s'applique (routes, jobs, handlers asynchrones, adapters, autres modules) et décider pour chacun, au lieu de les trouver un par un en codant.

   Quand la demande accuse un changement passé (« depuis la dernière mise à jour ») et que l'historique n'est pas disponible, reconstruire le contrat actuel à partir du code : enums d'erreur, exception handlers, configuration de sécurité. L'étiqueter `DÉDUIT`, pas `INCONNU`.
3. **Contrôles déclenchés.** N'ouvrir un contrôle que quand sa condition tient, d'après une preuve dans la demande ou le code. Un environnement imaginé ne déclenche pas de contrôle.

| Condition | Contrôle |
|---|---|
| Les données en base ou le schéma changent | Migration nécessaire ? Lignes existantes, ordre de déploiement, rollback des données (un rollback du code seul peut ne pas les rétablir) |
| Un contrat public change (API, événement, URL, valeur par défaut d'une prop, code d'erreur ou de statut) | Compatibilité pour les utilisateurs existants ; ajout ou breaking change |
| L'ancienne et la nouvelle version tournent ensemble (rolling deploy, front en cache, mobile) | Comportement avec des versions mélangées |
| Authentification, session, permissions, secrets ou données personnelles dans les logs | Surface de sécurité |
| Deux acteurs peuvent agir sur le même état en même temps (vérifier puis écrire, compteur partagé, effet externe) | Accès concurrents : ce qui les met en file (lock, niveau d'isolation, contrainte d'unicité), si l'étape retentée (retry) est idempotente, ce que voit celui qui perd la course |
| Hot path, boucles sur de grands ensembles, nouvelles requêtes | Performance, N+1 |
| Une nouvelle panne visible en production | Quel log ou quelle métrique la montre |

   Tous les contrôles dont la condition ne tient pas vont sur une seule ligne, `Pas déclenché : sécurité, performance, …`, sans commentaire.
4. **Vérifications.** Lister les contrôles minimaux qui prouvent le changement et l'absence de régression. Relier chacun à un effet, et utiliser les tests et contrôles de qualité existants du projet (les citer). Quand le projet n'a pas de tests, donner une liste de contrôles à la main.

## Ce que le skill rend
1. **Résumé :** niveau de portée, taille (petite / moyenne / grande) et un verdict condensé. Exemple : `changement local, 2 appelants sur 3 touchés`.
2. **Éléments touchés :** `élément | qui le lit | effet | preuve | étiquette`.
3. **Contrôles déclenchés :** chacun condensé. Pour une migration, écrire `nécessaire : oui/non, pourquoi, risques principaux`. Un plan de migration par étapes ne s'écrit que si je le demande.
4. **Cas limites**, liés à la demande.
5. **Vérifications**, chacune avec l'effet qu'elle couvre.
6. **Défauts à côté :** les défauts trouvés près du changement qui ne font pas partie de la demande, notés sans scénario ni correction, chacun condensé.
7. **Pas vérifié :**
   - ce qui a seulement été lu, sans être lancé
   - ce qui est hors de portée
   - quel comportement à l'exécution a été supposé

Longueur : la règle de qualité des règles communes, sans compte de mots.

Une conséquence à l'exécution déduite de la lecture du code est `DÉDUIT`, avec le code d'où elle est déduite : une citation ne couvre que ce que dit sa ligne.

## Limites

Les erreurs courantes sont les red flags des règles communes ; n'en citer un que s'il se déclenche. Les lignes ci-dessous sont les limites propres à ce skill.

| Limite franchie | Correction |
|---|---|
| Un plan de migration complet pour un changement qui ne fait qu'ajouter | `Migration nécessaire : non`, avec la raison |
