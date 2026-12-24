# spring-cloud-gateway

La porte d'entrée de GoodFood : le site web et l'appli mobile n'appellent qu'elle. Elle vérifie le jeton de la personne,
puis transmet la requête au bon service. Stack : **Java 21, Spring Boot 4.2, Spring Cloud Gateway (WebFlux)**
(décision D-40 du [livret Scrum](../../docs/livret-scrum.md)).

> **État** : les routes, le jeton exigé, le CORS, l'identifiant de corrélation et les erreurs (GF-28). La gateway se lance
> sur un poste, pas encore dans Minikube : il manque son image, son chart et les pages de connexion de Keycloak (GF-29).
> Elle ne regarde encore ni à quel service le jeton est destiné (GF-29), ni le rôle de la personne (GF-31).

## Organisation

```text
spring-cloud-gateway/
├── pom.xml                                dépendances et outils (détecté par la CI)
├── env.example                            modèle de configuration locale
├── src/main/resources/application.yaml    routes, délais, adresses, ports
├── src/main/java/com/goodfood/gateway/
│   ├── GatewayApplication.java            démarrage
│   ├── auth/                              qui peut appeler : jeton, CORS
│   ├── observability/                     identifiant de corrélation, une ligne de journal par requête
│   └── errors/                            réponse et ligne de journal de chaque erreur
└── src/test/java/com/goodfood/gateway/    tests, avec de faux services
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

Le préfixe reste quand il nomme la ressource (`orders`), il part quand il nomme le service (`catalog`). Pour ajouter une
route : `application.yaml`, puis une ligne dans `RoutingTest`.

`/livez` et `/readyz` répondent sans jeton : Kubernetes s'en servira pour savoir si la gateway va bien. L'état de santé
(`/actuator/health`) et les métriques (`/actuator/prometheus`) sont sur un autre port, 8081.

## Ce que la gateway contrôle

- **Le jeton** : un texte signé par Keycloak, qui dit qui est la personne. La gateway vérifie sa signature, l'adresse qui
  l'a émis et son expiration. Le service le revérifie, puis contrôle le rôle et le propriétaire.
- **Le site web qui appelle (CORS)** : dans un navigateur, seul le site `WEB_ORIGIN` a le droit d'appeler la gateway.
  `curl` et l'appli mobile ne sont pas concernés.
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
| `401` | Jeton refusé | Jeton expiré, abîmé, ou émis par une autre adresse que `PUBLIC_URL` | En demander un neuf, puis vérifier `PUBLIC_URL` |
| `403` | aucun, réponse vide | Un navigateur appelle depuis un autre site que `WEB_ORIGIN` | Vérifier `WEB_ORIGIN` |
| `404` | Route inconnue | Aucune route pour ce chemin | Relire le tableau des routes |
| `405`, `406` | Requête refusée | `/livez` ou `/readyz` appelé avec `POST`, `PUT`, `PATCH` ou `DELETE`, ou avec un en-tête `Accept` qui exclut le JSON | Corriger la méthode ou `Accept` |
| `414`, `431` | aucun, réponse vide | Adresse trop longue (`414`) ou en-têtes trop longs (`431`) | Les raccourcir |
| `503` | Service indisponible | Service arrêté ou qui coupe la connexion, ou clés de Keycloak injoignables | Lire le journal (ci-dessous) |
| `504` | Délai dépassé | Le service n'a pas répondu en 10 secondes | Lire le journal du service |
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

(Ligne raccourcie.) Ici, Catalog n'est pas démarré, ou son adresse est fausse : le port dit lequel. Quand le message contient
`Could not obtain the keys`, c'est Keycloak qui est en cause, et la fin dit pourquoi :

| À la fin du message | Ce qui se passe |
|---|---|
| `Connection refused` | Keycloak n'est pas démarré, ou `KEYCLOAK_URI` est fausse |
| `404 Not Found from GET …/certs` | Keycloak tourne sans le realm `goodfood`, ou `KEYCLOAK_URI` vise un autre programme |
| `ReadTimeoutException` | Keycloak accepte la connexion, mais ne répond pas |
| `Invalid JSON object` (avec un `500`) | `KEYCLOAK_URI` vise une adresse qui rend une page web, pas les clés de Keycloak |

Le journal écrit le chemin sans ses paramètres (`?…`), qui peuvent porter un code de connexion. Seule exception connue : si
l'adresse contient un espace brut, ce qui le suit est écrit. Ni un navigateur ni `curl` n'envoient cela.

## Configuration

Les variables sont dans [`env.example`](env.example), avec le rôle de chacune. Les huit adresses sont obligatoires : s'il en
manque une, la gateway ne démarre pas, et la ligne `ERROR` du journal la nomme.

## Commandes

Il faut un [JDK 21](https://adoptium.net/temurin/releases/?version=21) et
[Maven](https://maven.apache.org/install.html) 3.8.9 ou plus, qui télécharge le reste. Depuis ce dossier, dans un terminal
Bash (Git Bash sous Windows) :

```bash
# Tout vérifier, comme la CI : tests, couverture (target/site/jacoco/index.html) et SpotBugs, qui cherche les fautes probables
mvn verify

# Une seule classe de tests
mvn test -Dtest=RoutingTest
```

Les tests n'ont besoin ni de Docker, ni de Keycloak, ni des services : ils lancent la gateway avec de faux services et
signent eux-mêmes leurs jetons. Un seul cas, `/unknown-name` dans `RoutingTest`, a besoin d'un DNS qui répond : sans réseau,
il reçoit `504` au lieu de `503` et échoue.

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

### Obtenir un jeton à la main

Il faut Keycloak et son realm `goodfood` ([`infra/keycloak`](../../infra/keycloak/README.md), GF-30) sur
`http://localhost:8080`, et les outils `openssl`, `curl` et `jq`. Garder le même terminal pour les trois étapes. Dans les
commandes, `tr -d '\r'` retire la fin de ligne que les programmes Windows ajoutent, et qui fausserait la valeur.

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
