# Crédit GitHub Actions : combien, ce qui l'use, que faire quand il est vide

## Question

Le 25/12/2026, plus aucun contrôle ne se lançait sur les PR. Pourquoi, jusqu'à quand, et comment s'en sortir avant le rendu du 8 janvier 2027 ?

## Réponse

- **Cause** : le crédit gratuit de décembre était épuisé. Le message des runs : « The job was not started because recent account payments have failed or your spending limit needs to be increased. » Dernier run lancé le 24/12 à 11:21 (heure de Paris).
- **Combien** : pour ses dépôts privés, une organisation en offre Free a 12 $ de calcul par mois, soit environ 2 000 minutes Linux (12 / 0,006 $). Relevé de décembre : 2 012 minutes Linux et 21 minutes Windows. Les deux plus gros jours : 630 minutes le 23/12, 561 le 24/12.
- **Jusqu'à quand** : le crédit revient le 1er du mois à 00:00 UTC.
- **Ce qui l'usait** : chaque job est arrondi à la minute du dessus. Sur les 23 et 24/12 (1 205 minutes estimées d'après les jobs) : CI 42 %, Security 18 %, CD 11 %, Sonar 11 %, PR lint 8 %, Actions lockfile 7 %, envoi des paquets NuGet 3 %. Sept jobs de quelques secondes (`jira-key`, `Detect modules`, `ci-gate`, `actions-lockfile`, `secrets`, `charts`, la détection de la CD) comptaient pour 504 minutes, soit 42 %.
- **Retenu le 25/12/2026** : le dépôt est passé en public ([décision](../consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)). Les contrôles d'un dépôt public sont gratuits et sans limite ; ils sont repartis le jour même. Regrouper les petits jobs n'est donc plus utile.
- **Autre effet** : la machine d'un dépôt public a 4 CPU et 16 Go, contre 2 CPU et 8 Go pour un dépôt privé. Vu dans la CD du 25/12 : le nœud Minikube annonce 4 CPU, et nos pods en demandent 29 %.

## Façons de retrouver des contrôles

| Façon | Ce qu'elle règle | Ce qu'elle laisse |
|---|---|---|
| **Dépôt public (retenu)** | Contrôles gratuits et rulesets appliqués | Tout le code, l'historique et les journaux deviennent lisibles par tous |
| Moyen de paiement sur l'organisation, avec un budget | Les contrôles repartent sans attendre | Une personne donne sa carte. Il faut cocher « Stop usage when budget limit is reached », sinon le budget prévient seulement |
| GitHub Team par un enseignant (GitHub Global Campus) | Plus de crédit par mois, et les rulesets appliqués sur un dépôt privé | Un enseignant doit faire la demande ; délai `INCONNU` |
| Essai de GitHub Enterprise Cloud (30 jours) | Jusqu'à 3 000 minutes, sans moyen de paiement | Une organisation qui a une application du Marketplace peut ne pas être transférable (SonarQube Cloud est installé chez nous : `NON VÉRIFIÉ`) ; fin de l'essai pendant la période de la soutenance |
| Runner sur un PC de l'équipe | Plus de crédit utilisé pour ces jobs (`DÉDUIT`) | Même risque que Jenkins (DL-27) ; le PC doit être allumé |
| Attendre le 1er du mois | Rien à régler | Aucun contrôle GitHub d'ici là ; au rythme des 23 et 24/12, le crédit suivant durait 3 à 4 jours |

## Ce que ça dit pour la comparaison avec Jenkins (D-08)

Pendant la panne, Jenkins a continué sur un PC : build vert avec 219 tests le 25/12 à 13:52, puis un second build vert sans réseau. Il ne remplace pas tout : son pipeline ne construit que les services .NET, ne passe pas par Sonar, et rien ne s'affiche sur la PR.

## Sources

- Facturation d'Actions, « If your account does not have a valid payment method on file, usage is blocked once you consume the included compute usage » : https://docs.github.com/en/billing/concepts/product-billing/github-actions
- Machines des dépôts publics (« free and unlimited on public repositories ») et privés : source de la doc GitHub, `data/reusables/actions/supported-github-runners.md`, lue le 25/12/2026.
- Cycle de facturation : https://docs.github.com/en/billing/concepts/billing-cycles
- Budgets : https://docs.github.com/en/billing/concepts/budgets-and-alerts et https://docs.github.com/en/billing/how-tos/set-up-budgets
- Essai de GitHub Enterprise Cloud : https://docs.github.com/en/enterprise-cloud@latest/admin/overview/setting-up-a-trial-of-github-enterprise-cloud
- Relevé d'usage : API `/organizations/<organisation>/settings/billing/usage?year=2026&month=12`, le 25/12/2026.
- Répartition par job : API des runs et des jobs des 23 et 24/12, chaque job arrondi à la minute.
- Machine de la CD : run 51796845463, sur `dev` (`b9df35c`).

## Limites

- La répartition par job est une estimation : 1 205 minutes calculées, 1 191 dans le relevé d'usage pour les mêmes jours.
- Un budget ne compte que l'usage d'après sa création (page *Budgets*).
- Si le dépôt redevenait privé, tout ceci vaudrait de nouveau, avec un crédit à surveiller.

## Pourra resservir pour

GF-98 (comparaison de Jenkins et de GitHub Actions), GF-69, et tout changement des workflows.
