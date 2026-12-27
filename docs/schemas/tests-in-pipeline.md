# Place des tests dans la CI/CD

![Un tableau. En colonnes, le chemin d'un changement : commit, pull request, image, après déploiement, et à côté, en continu. En lignes, les exigences de qualité, de la fiabilité à la maintenabilité. Chaque case donne un type de test. Des barres rouges montrent ce qui s'arrête quand un test échoue : pas de fusion, image non déployée, pas de livraison.](tests-in-pipeline.png)

Source du dessin : [schemas.html](schemas.html#tests-in-pipeline). État du dépôt au 22/12/2026.

**Le message :** chaque test passe dès qu'il peut tourner. Les plus rapides arrêtent la fusion, les plus complets arrêtent la livraison.

## À dire à l'oral (environ deux minutes)

Montrer d'abord le haut, puis la colonne de gauche, puis les cinq colonnes dans l'ordre.

> En haut, le chemin d'un changement, de gauche à droite. Chaque barre rouge est une barrière : ce qui échoue ne passe pas. À gauche, les exigences de qualité, tirées de la norme ISO 25010, la plus importante en haut. Une case dit donc deux choses : quand le test passe, et ce qu'il protège.
>
> 1. **Au commit**, sur le poste, on cherche seulement les secrets. C'est rapide, mais contournable : la CI le refait.
> 2. **À la pull request**, chaque service est testé seul, mais avec une vraie base et un vrai RabbitMQ. C'est là que se voient les défauts qui coûtent de l'argent. Exemple : huit demandes identiques envoyées en même temps ne créent qu'une commande. On vérifie aussi les droits, les prix, les contrats entre services et la qualité du code. Un test échoue : on ne fusionne pas.
> 3. **L'image** du service est scannée avant d'être déployée.
> 4. **Après le déploiement**, l'application est entière. C'est seulement là qu'on peut tester le parcours complet, provoquer des pannes ou envoyer de la charge. Un test échoue : on ne livre pas.
> 5. **En continu**, à côté du chemin : des scans chaque semaine, la mutation chaque nuit, le pic de charge à la demande. Ils n'arrêtent rien, ils préviennent.
>
> L'idée à retenir : plus un test est rapide, plus il passe tôt ; plus il a besoin de l'application entière, plus il passe tard.
>
> Les pointillés sont décidés, pas encore exécutés. La pull request, elle, tourne déjà sur Catalog et Order : 191 tests verts.

## Les mots du schéma

| Mot | Ce qu'il veut dire ici |
|---|---|
| **Exigence de qualité** | Un attribut de la norme ISO/IEC 25010. L'ordre est celui des priorités de notre stratégie : en haut, une défaillance coûte de l'argent ou la confiance des clients |
| **Fusion** | Le changement entre dans la branche `dev` |
| **Livraison** | `dev` passe dans `main`, la version montrée : le Product Owner le demande à la fin du sprint (décision D-10) |
| **Seuil de qualité** | Le Quality Gate de Sonar : les conditions que le code nouveau doit remplir |
| **Contrat** | Le format écrit d'une API ou d'un message, que les deux services doivent respecter |
| **Mutation** | On abîme exprès le code, petit bout par petit bout : un bon test doit alors échouer |
| **HPA** | Ce qui ajoute des pods quand la charge monte ([kubernetes-components.md](kubernetes-components.md)) |

Les tests d'après le déploiement font partie de la phase 6, « Déployer », du [cycle de vie](devsecops-lifecycle.md) ; le scan de l'image, de la phase 5, « Publier ».

## Un exemple réel par exigence

Tests écrits par l'équipe, tous verts sur la PR #37 ([run du 22/12](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51017508960)). Le jury peut demander à en voir un.

| Exigence | Test | Ce qu'il prouve |
|---|---|---|
| Fiabilité | `Simultaneous_requests_with_the_same_key_create_one_order` | Huit demandes identiques en même temps, sur une vraie base PostgreSQL : une seule commande |
| Fiabilité | `A_message_redelivered_after_a_crash_is_not_applied_twice` | Une panne est simulée juste après le traitement d'un message, un vrai RabbitMQ le redonne : il n'est pas appliqué deux fois |
| Sécurité | `A_customer_cannot_read_the_order_of_another_customer` | Une cliente a passé une commande ; un autre client qui la demande reçoit un refus (403) |
| Adéquation fonctionnelle | `A_price_or_customer_sent_by_the_browser_is_ignored` | Un burger envoyé à 1 centime par le navigateur est facturé 11,90 €, le prix du catalogue |
| Compatibilité | `Generated_document_matches_the_versioned_contract` | Les API de Catalog et d'Order sont celles écrites dans leur contrat |

La maintenabilité se mesure avec le seuil de qualité de Sonar, pas avec un test. Performance, capacité d'interaction et flexibilité n'ont pas encore de test : leurs cases sont « prévu ».

## Questions probables du jury

**« Un contrôle a-t-il déjà arrêté une pull request ? »**
Oui. Le 22/12, le contrôle de configuration a refusé la PR #33 : le réglage du pod de Catalog n'interdisait pas les droits root. L'équipe a corrigé, et le même contrôle est passé au vert moins de dix minutes après le refus.

**« Pourquoi surtout des tests d'intégration, et pas une pyramide classique ? »**
Nos défauts graves sont entre le code et ce qu'il utilise : deux demandes en même temps, un message reçu deux fois, une règle de la base. Ils ne se voient qu'avec la vraie base et le vrai RabbitMQ.

**« Pourquoi ne pas jouer le parcours complet à chaque pull request ? »**
Il lui faut l'application entière, déployée. Sans lui, la CI répond en moins de deux minutes (1 min 39 s sur la PR #37). On garde cette réponse rapide pour chaque changement, et le parcours complet pour après la fusion. Sa durée reste à mesurer.

**« Un test rouge empêche-t-il vraiment de fusionner ? »**
Oui, GitHub bloque la fusion depuis que le dépôt est public (25/12) : voir la même question dans [devsecops-lifecycle.md](devsecops-lifecycle.md#questions-probables-du-jury).

**« Vos contrôles voient-ils vraiment votre code C# ? »**
Les tests, la recherche de secrets et, depuis GF-99, la recherche de failles dans les paquets, oui. Un contrôle passe encore à côté :

- **Sonar** : l'outil en place ne lit pas le C#. Le seuil de qualité est vert, mais sans avoir jugé ce code (GF-74).

Trivy lit les paquets dans un fichier qui fige leurs versions (`packages.lock.json`), que nos projets n'ont pas : la CI l'écrit juste avant le scan (GF-99). À l'essai sur Catalog, 62 paquets lus au lieu de 0 ; avec un paquet à faille critique ajouté exprès, le contrôle échoue. Avant, seul `dotnet restore` comparait les paquets aux failles connues, et ce n'est qu'un avertissement : il n'arrête rien. Pour Java, la CI télécharge aussi tous les paquets avant le scan (GF-28), car Trivy saute sans erreur ceux qu'il ne trouve pas.

**« Combien de tests, et comment savoir qu'ils sont bons ? »**
191 au 22/12 : 66 pour Catalog, 125 pour Order. Le nombre ne suffit pas : chaque nuit, la mutation abîmera le code exprès, et un bon test devra échouer (prévu). La couverture est suivie, mais ce n'est pas un but.

**« Que faites-vous d'un test qui passe une fois sur deux ? »**
On le corrige en priorité. On ne le désactive pas, et on ne le rend pas non bloquant : il cache peut-être un vrai défaut.

**« Pourquoi la performance arrive-t-elle si tard ? »**
Elle se mesure sur l'application déployée. Une commande en erreur met l'essai au rouge ; un double paiement le fera aussi, quand la Saga demandera les paiements (GF-112). Le temps de réponse a sa limite depuis la première mesure : 95 % des réponses en une seconde au plus, pendant l'essai complet. Après un déploiement, il s'affiche sans bloquer, car rien n'est encore mesuré sur les machines de GitHub.

**« Pourquoi le paiement est-il sur la ligne « Compatibilité » ? »**
Les mêmes cas tourneront contre notre faux paiement, le Mock, et contre Stripe de test. S'ils répondent pareil, le Mock peut remplacer Stripe dans tous les autres tests.

**« Et la recette, faite par une personne ? »**
Elle vient après le déploiement : un autre membre que l'auteur essaie `dev` sur son poste, puis le Product Owner demande la livraison. Le schéma ne montre que les tests automatiques ; la recette ne les remplace pas.

**« Un défaut passe quand même : que faites-vous ? »**
On écrit d'abord un test qui le reproduit et qui échoue, puis la correction. Le même défaut ne peut plus revenir sans être vu.

## Ce qui est « prévu », et ce qui lève la marque

| Élément | Ce qui manque au 22/12/2026 | La marque tombe quand |
|---|---|---|
| Colonne « Image » | Aucune image construite par la CD : les premiers `Dockerfile` sont dans les PR #33 et #37, pas encore fusionnées | le job `images` de `cd.yml` a construit et scanné une image |
| Colonne « Après déploiement » | Le chart commun (GF-65), puis les tests : parcours complet (GF-76), pannes (GF-81), charge (GF-80), scan de l'API (RES-4), Stripe de test (APP-17) | une case à la fois, au premier run du test dans `cd.yml` |
| Accessibilité | L'appli web n'a pas encore de code (GF-57) | le contrôle tourne dans la CI de l'appli web |
| Pic de charge et HPA | Le test de charge (GF-80) ; le HPA est écrit depuis le 26/12/2026 (GF-68) | la démonstration a été jouée une fois |
| Mutation chaque nuit | Le workflow est à créer (stratégie de tests, §10) | un premier score est sorti |

Pour retirer une marque sur le dessin : [README.md](README.md#mettre-à-jour-un-schéma).

## Preuves dans le dépôt

| Élément du schéma | Preuve |
|---|---|
| Exigences et leur ordre | [Stratégie de tests](../test-strategy.md#2-attributs-de-qualité-visés-isoiec-250102023) §2 |
| Étage de chaque test, ce qu'il bloque | [Stratégie de tests](../test-strategy.md#7-place-dans-la-cicd) §7 ; risque par risque : [§3](../test-strategy.md#3-risques-et-tests-par-catégorie) |
| Surtout de l'intégration | [Stratégie de tests](../test-strategy.md#4-forme--tester-chaque-service-avec-ses-vraies-dépendances) §4 |
| Commit : secrets | [.pre-commit-config.yaml](../../.pre-commit-config.yaml) ; essai du 13/12 : [note](../recherches/git-hooks-monorepo.md) |
| Pull request : unitaires, intégration, droits, contrats | Job `build` de [ci.yml](../../.github/workflows/ci.yml) ; 66 et 125 tests verts : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51017508960) |
| Pull request : secrets, dépendances | [security.yml](../../.github/workflows/security.yml) ; vert sur la PR #37 : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51017508967). Ce que Trivy lit : [note](../recherches/ci-scanner-actions.md) |
| Pull request refusée, puis acceptée | PR #33, job `dependencies` : [refus](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51016080933), [accord](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51017505803) |
| Pull request : analyse du code, seuil de qualité | [sonar.yml](../../.github/workflows/sonar.yml) ; PR #31 : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51016066982), qui dit « PASSED » et prévient que le C# n'est pas analysé |
| Image : scan | Job `images` de [cd.yml](../../.github/workflows/cd.yml) |
| Après déploiement | Job `deploy-minikube` de [cd.yml](../../.github/workflows/cd.yml), aujourd'hui avec un seul test : la charge réduite de [tests/performance](../../tests/performance/README.md) |
| En continu : scans de la semaine | `schedule` de [security.yml](../../.github/workflows/security.yml) ; scan du 21/12, vert : [run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/50780504057) |
| « Imposé par GitHub » | [ci-cd](../ci-cd.md#3-protection-de-dev-et-main) §3 |
| « Pas de livraison » | Même tableau du §7 de la stratégie de tests ; D-10 : [livret](../livret-scrum.md#5-décisions-déquipe) §5 |
| Performance, test instable, défaut échappé | [Stratégie de tests](../test-strategy.md#9-ce-quon-ne-teste-pas-ou-quon-teste-moins-et-pourquoi) §9, §7 et [§8](../test-strategy.md#amélioration-continue) |

`dotnet restore` compare les paquets aux failles connues et prévient sans bloquer : [documentation de NuGet](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages), lue le 22/12/2026. Le journal du run n'a montré aucun avertissement de ce type.
