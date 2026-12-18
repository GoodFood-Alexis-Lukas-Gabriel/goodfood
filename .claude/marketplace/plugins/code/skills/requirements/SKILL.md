---
name: requirements
description: Utiliser quand une demande, une spec ou un rapport de bug doit être compris avant toute conception ou tout code - demandes vagues ou d'une ligne, écrites par quelqu'un qui n'est pas technique, rapports de bug dont la cause est devinée par celui qui le signale, ou demandes que le code existant fait peut-être déjà.
allowed-tools: Read(/${CLAUDE_PLUGIN_ROOT}/shared/**)
metadata:
  version: 0.1.1
  sources: "ECC (affaan-m/everything-claude-code) agents/planner.md (Requirements Analysis) ; levnikolaevich/claude-code-skills ln-12-product-requirements-builder. Origine et choix : voir HISTORY.md (26/11/2026)."
---

# Comprendre la demande

## But
Transformer une demande en ce qui est su, ce qui est supposé et ce qui manque, et ne poser que les questions dont la réponse changerait la conception.

**Principe :** une question n'a sa place que si une autre réponse change le périmètre, l'acceptation ou la direction de la conception.

**RÈGLES COMMUNES :** lire `${CLAUDE_PLUGIN_ROOT}/shared/common-rules.md` (red flags, compte rendu, façon de citer).

À lancer au début de toute demande, avant `tradeoffs`. Cette étape reformule et qualifie le besoin ; ce qui ressemble à une solution relève de `tradeoffs`.

## Ce que le skill rend (dans cet ordre, sections vides omises)
1. **Verdict** (condensé, au sens des règles communes), l'un de :
   - `PRÊT` : assez pour concevoir, pas de question bloquante
   - `DÉJÀ FAIT` : le code fait déjà ce qui est demandé (une citation exigée ; sans elle, `INCOMPLET`)
   - `SANS FONDEMENT` : le code contredit la cause signalée (une citation exigée)
   - `INCOMPLET` : la conception peut commencer sur des hypothèses dites ; questions bloquantes plus bas
   - `BLOQUÉ` : l'intention essentielle manque, aucune conception sensée possible

   Puis `Taille : triviale | petite | moyenne | grande`, avec sa raison, condensée.
2. **Besoin** : l'objectif, condensé ; les acteurs ; le résultat attendu, observable.
3. **Faits** : seulement ce que dit la demande ou ce que tu as vérifié dans le code ou la doc, chacun avec sa source (`DEMANDE`, ou une citation).
4. **Contraintes** : dites ou imposées (la demande, les conventions, les règles de lint ou les tests d'architecture).
5. **Hypothèses** : ce que tu supposes pour avancer. Chacune porte `NON VÉRIFIÉ`, avec comment la vérifier. Un comportement d'exécution, de navigateur ou de plateforme que tu n'as pas vu dans le code va ici.
6. **Questions bloquantes.** Pour chacune :
   - la question
   - pourquoi la réponse change le périmètre, l'acceptation ou la conception
   - pour une décision, l'hypothèse par défaut si elle reste sans réponse ; pour une question sur un fait (ce qui existait, ce qu'un client a envoyé), `INCONNU`, avec qui peut répondre
7. **Notes non bloquantes** (chacune condensée) : ce qu'on a trouvé à côté et les risques, écrits comme des constats.
8. **Acceptation :** des conditions observables, indépendantes de toute réalisation. Chacune repose seulement sur les Faits ou sur des Hypothèses dites.

Longueur : la règle de qualité des règles communes, sans compte de mots.

## Test de la question bloquante
Une question n'est bloquante que si les trois tiennent :
1. sa réponse peut renverser le périmètre, l'acceptation ou la direction de la conception ;
2. le code et la doc disponibles ne peuvent pas trancher ;
3. la demande soulève le sujet, ou le plus petit changement ne peut pas se concevoir sans la réponse.

Si le code peut répondre, lire le code et noter la réponse dans les Faits. Un sujet que la demande ne soulève pas (durcissement, protection contre les abus, données personnelles, stratégie de test, performance) devient une note non bloquante avec une valeur par défaut dite, tant que le plus petit changement marche sans le trancher. Toute autre question devient une note non bloquante ou une valeur par défaut dite.

## Quand la demande est petite ou déjà couverte
Si le verdict est `PRÊT` avec une taille `triviale` ou `petite`, ou `DÉJÀ FAIT`, ou `SANS FONDEMENT` :
- poser 0 ou 1 question bloquante
- n'écrire aucun critère d'acceptation pour du travail nouveau, et n'ajouter aucun périmètre

Le résultat utile est alors la confirmation, avec sa preuve. Si le symptôme ne se trouve pas, poser au plus une question : celle qui permettrait de le reproduire.

## Aide-mémoire
| Situation | Où ça va |
|---|---|
| Dit dans la demande ou lu dans le code | Faits, avec la source |
| Supposé (comportement de navigateur ou d'exécution compris) | Hypothèses, `NON VÉRIFIÉ` |
| La réponse change la conception et le code ne peut pas le dire | Question bloquante |
| Sujet à côté, abus, données personnelles, tests, nettoyage | Note non bloquante (condensée) |
| Codes de réponse, forme de l'API, règles de validation | `tradeoffs` (étape suivante) |

## Limites

Les erreurs courantes sont les red flags des règles communes ; n'en citer un que s'il se déclenche. Les lignes ci-dessous sont les limites propres à ce skill.

| Limite franchie | Correction |
|---|---|
| Des critères d'acceptation pour une demande déjà faite | Verdict `DÉJÀ FAIT`, pas de section d'acceptation |
