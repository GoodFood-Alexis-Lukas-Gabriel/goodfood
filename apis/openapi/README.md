# apis/openapi

Contrats REST OpenAPI versionnés.

| Contrat | Service | Produit par |
|---|---|---|
| [`catalog-service.v1.json`](catalog-service.v1.json) | Catalog Service (GF-35) | Le code du service. Le test `OpenApiContractTests` compare ce fichier au document généré ; voir le [README du service](../../services/catalog-service/README.md#api) pour le régénérer. |
| [`order-service.v1.json`](order-service.v1.json) | Order Service (GF-38) | Le code du service, de la même façon ; voir le [README du service](../../services/order-service/README.md#api). |
| [`payment-service.v1.json`](payment-service.v1.json) | Payment Service (GF-71) : la route des webhooks de Stripe, la seule du service en dehors des sondes | À la main, car Django ne génère pas ce document. Les tests du service comparent ses routes, ses méthodes et ses réponses à ce que le service fait ; voir le [README du service](../../services/payment-service/README.md#webhooks-stripe). |
| [`delivery-service.v1.json`](delivery-service.v1.json) | Delivery Service (GF-51, GF-52, GF-53) | À la main, comme celui de Payment. Les tests du service comparent ses réponses à ce contrat ; voir le [README du service](../../services/delivery-service/README.md#api). |

Un changement qui casse un contrat change sa version, et le titre de la PR le dit
([conventions Git](../../docs/git-conventions.md#changement-incompatible)). Vers `main`, l'approbation d'un autre membre est
obligatoire ; vers `dev`, les relectures sont suspendues ([décisions](../../docs/consignes-et-decisions.md)).

> Squelette créé pour le POC (cf. [organisation du repository](../../docs/architecture-technique.md#7-organisation-du-repository)). À compléter par l'équipe.
