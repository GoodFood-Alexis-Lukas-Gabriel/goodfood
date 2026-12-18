---
name: data-model
description: Utiliser quand une demande range, agrège ou interroge des données d'une nouvelle façon - nouvelles entités, tables ou colonnes, données calculées ou dérivées, contraintes et invariants, liens entre entités et qui les possède, index pour un nouveau chemin d'accès, ou migration de schéma sur un modèle existant.
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/data-model/references/**), Read(/${CLAUDE_PLUGIN_ROOT}/skills/tradeoffs/references/**)
metadata:
  version: 0.1.1
  sources: "wshobson/agents postgresql-table-design (+ references/details.md) ; patterns de persistance de Fowler (PoEAA) ; compromis d'architecture des données de DDIA (Kleppmann et Riccomini, 2ᵉ éd.). Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Modéliser les données

## But
Changer le modèle de données aussi peu que le besoin le permet, écrire les invariants comme des contraintes, et dire ce que le changement fait aux données existantes.

**Principe :** chaque nouvelle table, colonne ou index nomme l'invariant ou le chemin d'accès que le modèle existant ne peut pas servir.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer). N'y citer un red flag que s'il se déclenche.
**PRINCIPES :** `${CLAUDE_PLUGIN_ROOT}/skills/data-model/references/modeling-principles.md` (identité, normalisation, contraintes, index, migrations, patterns de persistance comme Repository, Data Mapper ou Unit of Work, et compromis d'architecture des données comme l'isolation, les données calculées ou la réplication).
**ENTRÉE :** ce que tu lis dans le code : les entités existantes et les habitudes du schéma (nommage, migrations, ORM). Sans projet, la partie « Sans projet » des règles communes.

Les structures en mémoire et les algorithmes (regrouper, trier ou faire un top-N dans le code de l'application) relèvent du skill `data-structures`.

## L'échelle du modèle (s'arrêter à la première marche qui tient)
1. **Aucun changement de modèle.** Le besoin est une requête ou un accès à corriger sur les entités existantes.
2. **Réutiliser une entité existante.** De nouvelles valeurs ou lignes d'un type existant (un nouveau type d'événement ou une nouvelle valeur d'enum, par exemple).
3. **Étendre une entité existante** avec de nouveaux attributs.
4. **Nouvelle entité**, liée aux entités existantes.
5. **Nouvel aggregate ou stockage à part.**

Les marches se combinent : essayer les combinaisons des marches basses avant de monter, par exemple réutiliser une entité et ajouter une marque « traité » ou un curseur. Monter demande un invariant ou un chemin d'accès qu'aucune combinaison des marches basses ne peut tenir, guards dans l'application et contraintes ajoutées comprises. Le nommer. Qui possède quoi : des objets qui doivent toujours être cohérents ensemble forment un seul aggregate, avec un seul propriétaire (le root). Des objets qui peuvent être eventually consistent restent séparés et se désignent par leur identifiant.

## Ce que le skill rend (sauter les sections vides)
1. **Marche recommandée et portée :** la marche (ou la combinaison) recommandée, et pourquoi les marches basses et leurs combinaisons ne suffisent pas, en condensé ; puis le niveau de portée. La décision me revient.
2. **Changement du modèle :** `entité | changement | invariant → contrainte | provenance (source citée, niveau)`. N'y mettre que ce que toutes les alternatives crédibles ont en commun ; une partie discutée va sous « Alternatives ».
3. **Alternatives** (crédibles seulement) : chacune comme un choix ouvert pour moi, avec ce qu'elle apporte et ce qu'elle coûte.
4. **Données existantes :** `migration nécessaire : oui/non`, puis ce qui arrive aux lignes existantes, l'ordre de déploiement et le rollback des données.
5. **Chemins d'accès :** seulement les requêtes que la demande ajoute, avec l'index dont chacune a besoin.
6. **Cas de données à essayer :** les cas de données qui montreraient un modèle ou une requête faux. Exemple : plus de groupes que la limite, avec des effectifs inégaux.
7. **Pas vérifié :**
   - un comportement du moteur de base ou de l'ORM non vérifié dans la configuration ou la doc du projet ;
   - la vraie forme des données, quand seules des données de test ont été vues.

Longueur : la règle de qualité des règles communes, sans compte de mots.

## Repères rapides
| Besoin | Par défaut (conseil général, cède devant l'habitude du projet) |
|---|---|
| Valeur obligatoire | NOT NULL + DEFAULT |
| Règle métier sur une ligne | CHECK + NOT NULL |
| Ce que devient un enfant à la suppression | ON DELETE explicite (une décision sur la vie des données) |
| Argent | Décimal exact |
| Liste de statuts qui évolue | Lookup table ou valeur validée |
| Job relançable qui écrit des lignes | Clé d'unicité ou curseur, pour l'idempotence |
| Donnée calculée ou agrégée | Dire à quel point elle est à jour et comment on la recalcule |
