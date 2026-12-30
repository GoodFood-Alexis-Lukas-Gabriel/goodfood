# spring-cloud-gateway

La porte d'entrée de GoodFood : le site web et l'appli mobile n'appellent qu'elle. Elle vérifie le jeton de la personne,
puis transmet la requête au bon service. Elle sert aussi le site, à la même adresse que l'API. Stack : **Java 21,
Spring Boot 4.2, Spring Cloud Gateway (WebFlux)** (décisions D-40 et D-57 du [livret Scrum](../../docs/livret-scrum.md)).

> **État** : les routes, le jeton exigé, le CORS, l'identifiant de corrélation et les erreurs (GF-28) ; les pages de
> connexion de Keycloak, le contrôle du destinataire du jeton, l'image et le
> [chart](../../infra/helm/README.md#spring-cloud-gateway) (GF-29) ; le rôle exigé pour les missions du livreur et le
> passage des webhooks Stripe (GF-31, GF-90) ; le suivi en temps réel d'une livraison (GF-32) ; le site web, servi à la
> même adresse que l'API (GF-57).

## Organisation

```text
spring-cloud-gateway/
├── pom.xml                                dépendances et outils (détecté par la CI)
├── env.example                            modèle de configuration locale
├── Dockerfile, .dockerignore              image, construite par la CD
├── src/main/resources/application.yaml    routes, délais, adresses, ports
├── src/main/java/com/goodfood/gateway/
│   ├── GatewayApplication.java            démarrage
│   ├── auth/                              qui peut appeler : jeton, CORS
│   ├── observability/                     identifiant de corrélation, une ligne de journal par requête
│   └── errors/                            réponse et ligne de journal de chaque erreur
└── src/test/java/com/goodfood/gateway/    tests, avec de faux services et, pour la connexion, un vrai Keycloak
```

Les tests sont dans `src/test/java`, la place qu'attend Maven, et non dans un dossier `tests/`
([architecture §7](../../docs/architecture-technique.md#7-organisation-du-repository)).

Pour lire ce code sans connaître Spring :

- **Spring Boot** lance l'appli et lit `application.yaml`. `${ORDER_URI}` y prend la valeur de la variable d'environnement
  du même nom.
- **Spring Cloud Gateway** relaie les requêtes d'après les routes de ce fichier : il n'y a pas de code par route.
- **`@Component`, `@Configuration`, `@Bean`** : Spring crée ces objets au démarrage et les branche lui-même. C'est pourquoi
  rien ne les appelle dans le code.
- **`Mono`** : un résultat qui arrivera plus tard, comme une `Task` en C# ou une `Promise` en JavaScript.

## Routes

| Chemin public | Service | Chemin reçu par le service |
|---|---|---|
| `/catalog/**` | Catalog | sans `/catalog` : `/catalog/restaurants` arrive en `/restaurants` |
| `/orders/**`, `/customers/*/orders` | Order | inchangé |
| `/payments/**` | Payment | sans `/payments` : `/payments/webhooks/stripe` arrive en `/webhooks/stripe` |
| `/delivery/**` | Delivery | sans `/delivery` : `/delivery/deliveries/mine` arrive en `/deliveries/mine` |
| `/saga/**` | Saga | sans `/saga` |
| `/realms/goodfood/**`, `/resources/**` | Keycloak : pages de connexion et leurs images | inchangé |
| `/`, `/connexion/**`, `/restaurants/**`, `/panier`, `/commande`, `/commandes/**`, `/assets/**`, `/favicon.svg`, en `GET` seulement | [Le site](../../apps/customer-web/README.md) : ses pages et ses fichiers | inchangé |

Le préfixe reste quand il nomme la ressource (`orders`), il part quand il nomme le service (`catalog`). Pour ajouter une
route : `application.yaml`, puis une ligne dans `RoutingTest`.

Tous ces chemins demandent un jeton, sauf trois :

- les webhooks Stripe (`POST /payments/webhooks/stripe`), car Stripe n'en a pas et Payment vérifie leur signature ;
- les pages de Keycloak, car c'est là qu'on l'obtient. La gateway relaie ces pages et n'y ajoute que l'identifiant de
  corrélation. Le reste de Keycloak n'est pas public : ni sa console d'administration (`/admin`), ni le realm qui la
  protège (`/realms/master`) ;
- les pages du site, car c'est lui qui envoie la personne se connecter. Il ne contient aucune donnée : il les demande
  ensuite à l'API, avec le jeton.

**Une page ajoutée au site s'ajoute aussi ici**, dans `customer-web.public-paths` (`application.yaml`). Oubliée, elle
s'ouvre encore par un lien du site, mais la recharger ou coller son adresse donne `401`. `AccessTest` lit les pages dans le
code du site et échoue s'il en manque une. Une adresse mal tapée donne aussi `401`, en JSON, et non la page « introuvable »
du site (dette DL-60 du [livret](../../docs/livret-scrum.md)).

Une appli web ne peut pas lire le profil de la personne sur l'adresse `userinfo` de Keycloak : avant cet appel, le
navigateur demande la permission par une requête `OPTIONS`, et la gateway y répond à la place de Keycloak, sans la donner.
Le nom et l'e-mail sont déjà dans le jeton d'identité (`id_token`), reçu à la connexion.

`/livez` et `/readyz` répondent sans jeton : Kubernetes s'en sert pour savoir si la gateway va bien. L'état de santé
(`/actuator/health`) et les métriques (`/actuator/prometheus`) sont sur un autre port, 8081.

Deux métriques comptent les requêtes, leur durée et leurs erreurs :

- `spring_cloud_gateway_requests_seconds` : les requêtes relayées, par route (`routeId`). `outcome="SERVER_ERROR"` : le
  service a échoué ou ne répond pas. Ses tranches de durée donnent le temps de réponse de 95 % des requêtes.
- `http_server_requests_seconds` : toutes les requêtes reçues, donc aussi celles que la gateway refuse elle-même, comme une
  requête sans jeton (`401`).

## Suivre une livraison en temps réel

`GET /delivery/deliveries/by-order/{orderId}/stream` est une réponse qui reste ouverte (SSE) : l'état actuel, puis chaque
changement. La gateway relaie chaque message dès qu'il arrive. Dans un navigateur, lire ce flux avec `fetch` :
`EventSource` ne sait pas envoyer l'en-tête `Authorization`. Dans un terminal, avec un
[jeton](#obtenir-un-jeton-à-la-main) de client et GoodFood ouvert depuis Minikube :

```bash
curl -N -i "http://localhost:8080/delivery/deliveries/by-order/$order_id/stream" -H "Authorization: Bearer $token"
```

Chaque message est un événement `tracking`, en JSON.
L'appli y lit `status`, et `lastPosition` : `longitude`, `latitude` et `recordedAt`, l'heure du relevé (`null` avant la
première position). Le contrat complet : [`delivery-service.v1.json`](../../apis/openapi/delivery-service.v1.json).

**Un flux silencieux n'est pas une panne.** Un livreur arrêté, dont le téléphone continue d'envoyer sa position, donne un
message avec le même endroit et une heure plus récente. Si le téléphone n'envoie plus rien, Delivery n'écrit qu'un signe de
vie toutes les 15 secondes. L'appli ne montre pas d'erreur : un badge « en direct », rouge ou gris, et l'heure de la
dernière position le disent (décision D-49 du [livret](../../docs/livret-scrum.md),
[règle du badge](../../docs/recherches/courier-position-freshness.md)).

**Le délai de 10 secondes ne vaut qu'à l'ouverture.** C'est le temps que la gateway laisse à Delivery pour commencer à
répondre ; d'habitude, il lui faut quelques millisecondes. Une fois la réponse commencée, un silence ne coupe plus rien. Si
Delivery commence trop tard, la gateway a déjà répondu `504` et la réponse de Delivery est perdue. Cette durée est
provisoire : elle a été
[mesurée sur un PC](../../docs/recherches/gateway-and-keycloak.md#suivi-de-livraison-en-temps-réel-gf-32), pas encore dans
le cluster.

**Repli** : `GET /delivery/deliveries/by-order/{orderId}` donne le même état, en une réponse ordinaire.

| Ce que voit l'appli | Ce qu'elle fait |
|---|---|
| Statut `DELIVERED` | S'arrêter |
| Le flux se ferme avant, proprement ou en erreur (Delivery le ferme quand le jeton expire, au bout de 5 minutes) | Attendre 3 secondes, puis le rouvrir avec un jeton valide |
| Plus rien depuis 30 secondes, pas même le signe de vie | La connexion est morte : fermer le flux et le rouvrir |
| `500`, `503`, `504`, ou aucune réponse à l'ouverture | Relire l'adresse de repli toutes les 3 secondes ; dès qu'elle répond `200`, rouvrir le flux |
| `401` | Demander un jeton neuf, puis rouvrir |
| `403` | S'arrêter : ce n'est pas la commande de cette personne, ou c'est un compte de livreur |
| `404` | La livraison n'existe pas encore : réessayer après 3 secondes, sauf si la commande est annulée |

## Ce que la gateway contrôle

- **Le jeton** : un texte signé par Keycloak, qui dit qui est la personne. La gateway vérifie sa signature, l'adresse qui
  l'a émis, son expiration et son destinataire : Keycloak y écrit la liste des services auxquels il est destiné (`aud`), et
  `spring-cloud-gateway` doit en être. Le service le revérifie, puis contrôle le rôle et le propriétaire.
- **Le rôle, pour les missions du livreur seulement** : `GET /delivery/deliveries/available`, `GET /delivery/deliveries/mine`
  et tout `POST` sous `/delivery/deliveries/` demandent `COURIER`. Un client peut donc suivre sa livraison, pas en accepter
  une. Delivery revérifie ce rôle. Pour toutes les autres routes, seul le service connaît la règle (décision D-43 du
  [livret](../../docs/livret-scrum.md)).
- **Le site web qui appelle (CORS)** : dans un navigateur, deux sites ont le droit d'appeler l'API. Celui que sert la
  gateway a la même adresse qu'elle : le navigateur ne lui demande aucune permission. Celui de `WEB_ORIGIN`, lancé avec
  `npm run dev` pendant le développement, a une autre adresse : la gateway l'autorise. `curl` et l'appli mobile ne sont
  pas concernés. Pour ses pages, Keycloak applique ses propres règles.
- **L'identifiant de corrélation** (`X-Correlation-Id`) : gardé s'il est reçu, créé sinon. Il est dans la réponse, chez le
  service et dans le journal.

## Erreurs

Ce tableau liste les erreurs que la gateway rend elle-même. Quand elles ont un corps, il est en
`application/problem+json`, comme celui des services : `{"status":404,"title":"Route inconnue"}`. Une autre erreur, ou un
autre `title`, vient du service : la gateway la transmet telle quelle.

| Statut | `title` | Cause | Que faire |
|---|---|---|---|
| `400` | aucun, réponse vide | Adresse refusée par sécurité (`//`, `..` ou `;`), ou mal formée (barre verticale ou `%` non encodé) | Corriger l'adresse |
| `401` | Authentification requise | Pas de jeton | Ajouter l'en-tête `Authorization: Bearer <jeton>` |
| `401` | Jeton refusé | Jeton expiré, abîmé, émis par une autre adresse que `PUBLIC_URL`, ou pas destiné à la gateway (`aud`) | En demander un neuf, puis vérifier `PUBLIC_URL`, puis les audiences du [realm](../../infra/keycloak/README.md) |
| `403` | Accès refusé | Mission du livreur demandée sans le rôle `COURIER` | Se connecter avec un compte de livreur |
| `403` | aucun, réponse vide | Un navigateur appelle depuis un site qui n'est ni celui de la gateway, ni `WEB_ORIGIN` | Vérifier l'adresse ouverte dans le navigateur, puis `WEB_ORIGIN` |
| `404` | Route inconnue | Aucune route pour ce chemin | Relire le tableau des routes |
| `405`, `406` | Requête refusée | `/livez` ou `/readyz` appelé avec `POST`, `PUT`, `PATCH` ou `DELETE`, ou avec un en-tête `Accept` qui exclut le JSON | Corriger la méthode ou `Accept` |
| `414`, `431` | aucun, réponse vide | Adresse trop longue (`414`) ou en-têtes trop longs (`431`) | Les raccourcir |
| `503` | Service indisponible | Service arrêté ou qui coupe la connexion, ou clés de Keycloak injoignables | Lire le journal (ci-dessous) |
| `504` | Délai dépassé | Le service n'a pas commencé à répondre en 10 secondes | Lire le journal du service |
| `500` | Erreur interne | Tout le reste | Lire le journal (ci-dessous) |

### Trouver la cause

La réponse ne dit jamais la cause, pour ne rien apprendre à un attaquant. Elle est dans le journal de la gateway, qui écrit
une ligne JSON par événement :

1. Copier l'en-tête `X-Correlation-Id` de la réponse (`curl -i`, ou l'onglet Réseau du navigateur). Une réponse vide (`400`,
   `414`, `431`) peut ne pas en avoir : le refus arrive alors avant que l'identifiant soit créé.
2. Chercher cet identifiant dans le journal. La ligne `ERROR` donne la cause d'un `500`, d'un `503` ou d'un `504`. S'il n'y
   en a pas, l'erreur vient du service : lire son journal.
3. Lire la fin du message. Chaque ` <- ` sépare une erreur de ce qui l'a provoquée : la vraie cause est la dernière.

```json
{"log":{"level":"ERROR"},"message":"GET /catalog/restaurants 503 SERVICE_UNAVAILABLE : … Connection refused: localhost/…:5136 <- … Connection refused","correlationId":"7e1ff69d-b268-4ceb-96c1-2a6e1abae184"}
```

(Ligne raccourcie.) Ici, Catalog n'est pas démarré, ou son adresse est fausse : le chemin demandé et l'adresse disent quel
service est en cause. Un chemin en `/realms/` ou `/resources/` : c'est Keycloak, et personne ne peut plus se connecter. Quand
le message contient `Could not obtain the keys`, c'est aussi Keycloak, et la fin dit pourquoi :

| À la fin du message | Ce qui se passe |
|---|---|
| `Connection refused` | Keycloak n'est pas démarré, ou `KEYCLOAK_URI` est fausse |
| `404 Not Found from GET …/certs` | Keycloak tourne sans le realm `goodfood`, ou `KEYCLOAK_URI` vise un autre programme |
| `ReadTimeoutException` | Keycloak accepte la connexion, mais ne répond pas |
| `Invalid JSON object` (avec un `500`) | `KEYCLOAK_URI` vise une adresse qui rend une page web, pas les clés de Keycloak |

Le journal écrit le chemin sans ses paramètres (`?…`), qui peuvent porter un code de connexion. Seule exception connue : si
l'adresse contient un espace brut, ce qui le suit est écrit. Ni un navigateur ni `curl` n'envoient cela.

## Configuration

Les variables sont dans [`env.example`](env.example), avec le rôle de chacune. Les neuf adresses sont obligatoires : s'il en
manque une, la gateway ne démarre pas, et la ligne `ERROR` du journal la nomme.

## Commandes

Il faut un [JDK 21](https://adoptium.net/temurin/releases/?version=21),
[Maven](https://maven.apache.org/install.html) 3.8.9 ou plus, qui télécharge le reste, et Docker démarré. Depuis ce dossier,
dans un terminal Bash (Git Bash sous Windows) :

```bash
# Tout vérifier, comme la CI : tests, couverture (target/site/jacoco/index.html) et SpotBugs, qui cherche les fautes probables
mvn verify

# La même chose sans Docker, donc sans le test qui se connecte à un vrai Keycloak
mvn verify -Dtest='!LoginThroughGatewayTest'

# Une seule classe de tests
mvn test -Dtest=RoutingTest
```

`LoginThroughGatewayTest` lance Keycloak dans Docker, avec la version et le realm de
[son chart](../../infra/helm/charts/keycloak), et s'y connecte à travers la gateway comme le ferait un navigateur. La
première fois, il télécharge l'image de Keycloak (750 Mo).

Les autres tests n'ont besoin ni de Docker, ni de Keycloak, ni des services : ils lancent la gateway avec de faux services
et signent eux-mêmes leurs jetons. Un seul cas, `/unknown-name` dans `RoutingTest`, a besoin d'un DNS qui répond : sans
réseau, il reçoit `504` au lieu de `503` et échoue.

### Lancer la gateway seule

```bash
cp env.example .env            # une seule fois ; .env est ignoré par Git
set -a; source .env; set +a    # donne les variables à ce terminal
mvn spring-boot:run            # Ctrl+C pour l'arrêter
```

Puis, dans un autre terminal :

```bash
curl -i http://localhost:8090/orders/1        # 401 : elle tourne, et demande un jeton
curl http://localhost:8081/actuator/health    # "status":"UP"
```

Si un port est déjà pris, changer `SERVER_PORT`, ou ajouter `MANAGEMENT_SERVER_PORT` à `.env` pour le 8081, que Payment et
Delivery utilisent aussi.

### Lancer l'image

```bash
docker build -t spring-cloud-gateway .
docker run --read-only --tmpfs /tmp -p 8080:8080 -p 8081:8081 \
  -e PUBLIC_URL=... -e KEYCLOAK_URI=... -e WEB_ORIGIN=... \
  -e CATALOG_URI=... -e ORDER_URI=... -e PAYMENT_URI=... -e DELIVERY_URI=... -e SAGA_URI=... \
  -e CUSTOMER_WEB_URI=... \
  spring-cloud-gateway
```

Java 21 sur Alpine, utilisateur non-root (UID 10001), système de fichiers en lecture seule avec `/tmp` inscriptible. Au
repos, la gateway prend environ 200 Mio. Dans le conteneur, `localhost` est le conteneur lui-même : les adresses
d'`env.example` n'y mènent pas aux programmes lancés sur le PC.

Pour lancer la gateway avec tout GoodFood, passer plutôt par [Minikube](../../infra/minikube/README.md#ouvrir-goodfood).

### Obtenir un jeton à la main

Avec GoodFood ouvert depuis Minikube, [un script](../../infra/keycloak/README.md#les-comptes-de-démonstration) rend le jeton
en une commande. Les étapes ci-dessous passent par la page de connexion : pour la montrer, ou pour essayer la gateway seule.

Il faut Keycloak et son realm `goodfood` ([`infra/keycloak`](../../infra/keycloak/README.md), GF-30) sur
`http://localhost:8080`, et les outils `openssl`, `curl` et `jq`. Avec GoodFood ouvert depuis Minikube, cette adresse est
celle de la gateway, qui relaie Keycloak : à l'étape 3, mettre alors 8080 à la place de 8090.

Garder le même terminal pour les trois étapes. Dans les commandes, `tr -d '\r'` retire la fin de ligne que les programmes
Windows ajoutent, et qui fausserait la valeur.

1. Fabriquer l'adresse de connexion :

   ```bash
   keycloak=http://localhost:8080/realms/goodfood/protocol/openid-connect
   verifier=$(openssl rand -hex 32 | tr -d '\r')
   challenge=$(printf '%s' "$verifier" | openssl dgst -sha256 -binary | openssl base64 -A | tr '+/' '-_' | tr -d '=')
   echo "$keycloak/auth?client_id=goodfood-web&response_type=code&scope=openid&redirect_uri=http://localhost:5173/&code_challenge=$challenge&code_challenge_method=S256"
   ```

2. Ouvrir cette adresse dans un navigateur et se connecter avec un compte de démonstration, par exemple `demo-client`. Le
   navigateur arrive sur `http://localhost:5173/?…&code=…`. La page peut être en erreur : seule son adresse compte.

3. Dans la minute, échanger ce qui suit `code=` contre un jeton, puis s'en servir :

   ```bash
   code='…'    # ce qui suit code= dans l'adresse
   token=$(curl -s "$keycloak/token" -d grant_type=authorization_code -d client_id=goodfood-web \
     -d redirect_uri=http://localhost:5173/ -d code="$code" -d code_verifier="$verifier" |
     jq -r .access_token | tr -d '\r')
   curl -i http://localhost:8090/orders/1 -H "Authorization: Bearer $token"
   ```

Un `503` est normal si Order n'est pas démarré : le jeton, lui, est accepté. Mais si le journal dit
`Could not obtain the keys`, la gateway n'a pas pu lire les clés de Keycloak, donc pas vérifié le jeton.

Le jeton vaut 5 minutes. Ne jamais le coller dans un ticket, une PR ou un journal : qui l'a agit à la place de la personne.
