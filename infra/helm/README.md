# infra/helm

Charts Helm (umbrella + sous-charts par service).

> Squelette créé pour le POC (cf. [organisation du repository](../../docs/architecture-technique.md#7-organisation-du-repository)). À compléter par l'équipe.

## Sous-charts

| Chart | Service | Ticket |
|---|---|---|
| [`charts/catalog-service`](charts/catalog-service) | Catalog Service (ASP.NET Core) | GF-36 |

Le chart umbrella, qui réunit les sous-charts, reste à faire (GF-65).

### catalog-service

Prérequis : un Secret qui contient la chaîne de connexion PostgreSQL, créé hors Git (GF-67).
Son nom et sa clé sont dans `database.existingSecret` et `database.connectionStringKey`
(par défaut `catalog-db` et `connection-string`). Sans valeur, le rendu échoue avec un message
explicite.

Le chart déploie :

- un `Deployment` : sondes `startup`, `liveness` (`/health/live`) et `readiness`
  (`/health/ready`), requêtes et limites de ressources (nécessaires au HPA), conteneur
  non-root en lecture seule ;
- un `Service` qui n'expose que le port de l'API (8080) ; le port de gestion (8081, `/metrics`)
  n'est lu que par Prometheus, sur le pod (annotations `prometheus.io/*`) ;
- un `Job` de migration (hook `pre-install,pre-upgrade`) qui lance `migrate` une seule fois
  avant les pods : migrations EF Core et seed idempotent. `migration.enabled: false` le retire.

```bash
helm lint --strict charts/catalog-service
helm template catalog charts/catalog-service
```

**Attention :** l'étape `deploy-minikube` de `cd.yml` prend le premier `Chart.yaml` trouvé
sous `infra/helm`. Tant que l'umbrella (GF-65) n'existe pas, elle installerait ce sous-chart
seul, sans le Secret `catalog-db`.
