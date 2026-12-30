# Gateway Spring et Keycloak : de quoi concevoir GF-28 à GF-31

Piste, pas une décision (voir le [README](README.md) de ce dossier). Ce qui a été
retenu pour GF-30 est dans [`infra/keycloak/`](../../infra/keycloak/README.md),
avec ses raisons dans le [livret](../livret-scrum.md), D-41 et D-42 ; la liste
est [plus bas](#retenu-pour-gf-30-le-23122026).

## Question

Date : 2026-12-22. Que faut-il savoir pour concevoir, sans nouvelle recherche,
quatre tickets qui se suivent : GF-30 (realm `goodfood` importable), GF-28
(routes de la gateway), GF-29 (validation du JWT) et GF-31 (contrôle d'accès
dans les services) ?

Contraintes prises pour acquises : Spring Cloud Gateway, Keycloak dans le
cluster, Helm, un nœud Minikube de 4 CPU et 6 Gio (8 Gio pour la démonstration,
GF-64), et la configuration des services .NET des PR #31 à #37 (pas encore
fusionnées) :
`Auth__Authority=http://keycloak:8080/realms/goodfood`, rôles dans
`realm_access.roles`, identité dans `sub`, audience non vérifiée (DL-10),
Catalog et Order sur 8080 (API) et 8081 (métriques).

## Réponse

« Essayé » : lancé le 22/12/2026 dans des conteneurs jetables, avec un projet
et un realm d'essai qui ne sont pas gardés dans le dépôt. Une autre date est
dite sur place. Dans Minikube : Keycloak le 23/12 (§5), puis la gateway devant
lui et devant les services le 25/12 (§9).

### 1. Versions

| Composant | Version | Fin de support libre |
|---|---|---|
| Spring Boot | 4.2.1 | 4.2.x : 31/12/2027 |
| Spring Cloud | 2026.0.1 | 2026.0.x : 31/12/2027 |
| Spring Cloud Gateway (géré par le train) | 5.1.1 | 5.1.x : 31/12/2027 |
| Spring Security (géré par Boot) | 7.2.1 | suit Boot |
| Java | 21 (Temurin) | Boot 4.2 accepte Java 17 à 27 |

- Le JDK 21 de la CI convient.
- La ligne d'avant (Boot 4.1.x avec Spring Cloud 2025.1.x) s'arrête le
  31/07/2027.

Le `pom.xml` utile. Essayé : il se construit et ses tests passent.

```xml
<parent>
  <groupId>org.springframework.boot</groupId>
  <artifactId>spring-boot-starter-parent</artifactId>
  <version>4.2.1</version>
  <relativePath/>
</parent>
<properties>
  <java.version>21</java.version>
  <spring-cloud.version>2026.0.1</spring-cloud.version>
</properties>
<dependencyManagement><dependencies><dependency>
  <groupId>org.springframework.cloud</groupId>
  <artifactId>spring-cloud-dependencies</artifactId>
  <version>${spring-cloud.version}</version>
  <type>pom</type><scope>import</scope>
</dependency></dependencies></dependencyManagement>
<dependencies>
  <!-- org.springframework.cloud : spring-cloud-starter-gateway-server-webflux -->
  <!-- org.springframework.boot  : spring-boot-starter-security-oauth2-resource-server -->
  <!-- org.springframework.boot  : spring-boot-starter-actuator -->
  <!-- io.micrometer             : micrometer-registry-prometheus (runtime) -->
  <!-- org.springframework.boot  : spring-boot-starter-webflux-test (test) -->
  <!-- org.springframework.boot  : spring-boot-starter-security-oauth2-resource-server-test (test) -->
</dependencies>
```

Piège : l'ancien nom `spring-boot-starter-oauth2-resource-server` existe encore,
marqué obsolète.

### 2. Gateway WebFlux ou WebMVC

| | WebFlux | WebMVC |
|---|---|---|
| Artefact | `spring-cloud-starter-gateway-server-webflux` | `spring-cloud-starter-gateway-server-webmvc` |
| Préfixe des propriétés | `spring.cloud.gateway.server.webflux.*` | `spring.cloud.gateway.server.webmvc.*` |
| Serveur | Netty, pas de conteneur de servlets | Tomcat ou Jetty |
| WebSocket | intégré, routes `ws://` ou `http://` | depuis 5.1.0 (20/11/2026), avec `spring-boot-starter-websocket` |
| SSE | `text/event-stream` relayé (essayé le 26/12, §6) | `text/event-stream` dans les types « streaming » par défaut |
| Retrait de préfixe | filtre `StripPrefix` | filtre `StripPrefix` |
| CORS global | propriétés `globalcors`, ou Spring Security | Spring MVC ou Spring Security (pas de `globalcors` dans la doc) |
| Délais | `...webflux.httpclient.connect-timeout`, `response-timeout`, et par route | `spring.http.clients.connect-timeout`, `read-timeout` |

La documentation présente les deux variantes sans en conseiller une.

**Recommandation : WebFlux.** Le relais WebSocket y est ancien (celui de WebMVC
a un mois), le filtre et la configuration de cette note y ont été essayés, et
la gateway n'a ni base ni logique métier qui demanderait du code bloquant. Coût :
écrire en Reactor les deux ou trois petites classes. WebMVC se défend si
l'équipe préfère un code impératif.

### 3. Adresse publique et `iss` du token

C'est le point le plus risqué.

**Le problème.** Le navigateur demande son token à `http://localhost:<port>`, les
services joignent Keycloak par `http://keycloak:8080`. Sans réglage, l'`iss` du
token dépend de l'adresse par laquelle on l'a demandé : le service compare avec
l'adresse interne et répond `401`.

**Le réglage qui marche** (Keycloak 26.8.4) :

```text
KC_HOSTNAME=http://localhost:<port public>   # URL complète, port compris
KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true
KC_HTTP_ENABLED=true
```

Essayé : `/.well-known/openid-configuration` appelé par une **autre** adresse que
l'adresse publique renvoie :

| Champ | Valeur |
|---|---|
| `issuer`, `authorization_endpoint`, `end_session_endpoint` | adresse **publique** |
| `token_endpoint`, `jwks_uri` | adresse **par laquelle on appelle** |

Un token demandé par l'adresse interne porte quand même l'`iss` public (essayé).

`KC_PROXY_HEADERS` n'a pas été nécessaire avec une URL publique complète
(essayé à travers la gateway, connexion complète). Si on le met, la doc demande
que le proxy écrase les en-têtes `X-Forwarded-*`.

**Côté services :**

- **.NET** (Catalog, Order) : **accepte** le token. L'émetteur lu dans le
  document de découverte (donc l'adresse publique) est un émetteur valide, même
  si `Authority` est l'adresse interne. Aucun changement de leur code ni de
  leurs charts. Lu dans la source (`Validators.cs`), puis **essayé** avec les
  images construites depuis la branche de la PR #37 :
  - Catalog : `401` sans jeton, `200` pour `demo-client`, `403` pour
    `demo-livreur` ;
  - Order, sur une commande qui n'existe pas : `401` sans jeton, `404` pour
    `demo-client`, `403` pour `demo-livreur`. Mêmes réponses en direct et à
    travers la gateway.
- **Spring** (gateway, Notification) : ne **pas** donner l'adresse interne en
  `issuer-uri` seul. Spring exige que l'`issuer` du document soit égal à
  `issuer-uri`, sinon chaque requête échoue. Donner les deux :

```yaml
spring:
  security:
    oauth2:
      resourceserver:
        jwt:
          issuer-uri: ${AUTH_ISSUER_URI}    # adresse publique : comparée à `iss`
          jwk-set-uri: ${AUTH_JWK_SET_URI}  # http://keycloak:8080/realms/goodfood/protocol/openid-connect/certs
```

  Avec `jwk-set-uri`, rien n'est demandé à Keycloak au démarrage : la gateway
  démarre même s'il n'est pas prêt. Avec `issuer-uri` seul, la découverte est
  repoussée à la première requête avec un token (pas au démarrage).
- **Django** (Payment, Delivery) : même forme, émetteur public et clés par
  l'adresse interne (DÉDUIT, bibliothèque non choisie).

Essayé : clés injoignables et jamais lues, la gateway démarre, `health` répond
`200`, mais une requête avec token répond **`500`**, pas `401` ni `503`.

**Quand Keycloak s'arrête ou redémarre** (essayé avec Catalog et une gateway
d'essai, base `dev-file`) :

| Keycloak | Côté Catalog (.NET) | Côté gateway (Spring) |
|---|---|---|
| arrêté | un jeton déjà émis passe (clés gardées en mémoire, comme le veut ISOL-5) | même chose (DÉDUIT : un ancien jeton passe encore juste après une recréation) |
| recréé une fois avec une base vide, donc de nouvelles clés | les nouveaux jetons sont refusés (`401`) pendant 2 à 6 s ; les anciens passent encore | les nouveaux passent en 0,5 s ; dès le premier, les anciens sont refusés, même avec 285 s à vivre |
| recréé **deux fois en moins de 5 minutes**, base vide | les nouveaux jetons sont refusés pendant **4 min 49 s** : .NET attend 5 minutes avant de relire les clés une seconde fois | comme la première fois |
| recréé deux fois, base vide, **clé de signature fixe** (§4) | aucun refus, ni ancien ni nouveau | aucun refus |
| recréé une fois avec le même volume `/opt/keycloak/data` | non essayé | aucun refus |

- Base vide : le jeton de renouvellement est refusé (`400 invalid_grant`), même
  avec une clé fixe. La personne se reconnecte une fois. Son `sub` reste le même,
  grâce aux `id` fixes du realm.
- Même volume : la session continue, mais un fichier realm modifié est ignoré
  (« Import skipped »).
- Le délai de 5 minutes se règle côté .NET (`RefreshInterval`) ; ni Catalog ni
  Order ne le font. Order n'a pas été essayé ici (même bibliothèque, DÉDUIT).

**Trois montages.**

| Montage | Ce que c'est | Règle | Laisse |
|---|---|---|---|
| A. Deux adresses | un `port-forward` vers Keycloak, un vers la gateway ; `KC_HOSTNAME` = adresse de Keycloak | le plus simple, rien à configurer dans la gateway | deux commandes à garder ouvertes ; la console d'administration est joignable par le même port (sur le réseau local avec `--address 0.0.0.0` pour le téléphone) ; contredit RES-1 |
| B. Une adresse, par la gateway | la gateway relaie `/realms/goodfood/**` et `/resources/**` ; `KC_HOSTNAME` = adresse de la gateway | un seul `port-forward` ; `/admin` et le realm `master` ne sont pas exposés (RES-1) ; même chose pour le poste et le téléphone | plus de réglages (ci-dessous) ; gateway arrêtée = plus de connexion |
| C. Nom `keycloak` dans le fichier `hosts` | `KC_HOSTNAME=http://keycloak:8080` partout | aucun réglage d'émetteur | ne marche pas sur un téléphone ; droits d'administrateur sur chaque poste. À écarter |

**Recommandation : B**, essayé de bout en bout, par un script puis dans un vrai
navigateur (Chromium 156) : page de connexion, fichiers statiques, envoi du
formulaire, échange du code avec PKCE, route protégée. La route :

```yaml
- id: keycloak
  uri: http://keycloak:8080
  predicates: [ "Path=/realms/goodfood/**,/resources/**" ]
  filters:
    - PreserveHostHeader   # sinon le navigateur reçoit des URL internes (DÉDUIT du tableau ci-dessus)
```

Trois réglages sont **obligatoires** :

1. `PreserveHostHeader` : la gateway remplace sinon l'en-tête `Host` (essayé
   vers un faux service) ;
2. **une chaîne de sécurité à part pour ces deux chemins**, sans CORS, sans CSRF
   et sans les en-têtes de Spring Security : Keycloak s'en charge lui-même.
   Essayé : le navigateur envoie le formulaire de connexion avec `Origin: null`
   (la page de Keycloak lui demande `no-referrer`), et une gateway qui applique
   son CORS à ces chemins répond `403`. Personne ne peut alors se connecter, et
   un essai par script ne le montre pas ;
3. **pas de bean `CorsConfigurationSource`** : Spring Security s'en sert tout
   seul pour toutes les chaînes, et le `403` revient (essayé). La configuration
   CORS se donne à la seule chaîne de l'API.

```java
@Bean
@Order(1)
SecurityWebFilterChain keycloakPages(ServerHttpSecurity http) {
    return http
            .securityMatcher(ServerWebExchangeMatchers.pathMatchers("/realms/goodfood/**", "/resources/**"))
            .authorizeExchange(exchanges -> exchanges.anyExchange().permitAll())
            .cors(ServerHttpSecurity.CorsSpec::disable)
            .csrf(ServerHttpSecurity.CsrfSpec::disable)
            .headers(ServerHttpSecurity.HeaderSpec::disable)
            .build();
}

@Bean
@Order(2)
SecurityWebFilterChain api(ServerHttpSecurity http) {
    return http
            .csrf(ServerHttpSecurity.CsrfSpec::disable)
            .cors(cors -> cors.configurationSource(corsOfTheWebApp()))   // jamais un bean
            .authorizeExchange(exchanges -> exchanges
                    .pathMatchers("/actuator/health/**", "/actuator/prometheus").permitAll()
                    .anyExchange().authenticated())
            .oauth2ResourceServer(resourceServer -> resourceServer.jwt(Customizer.withDefaults()))
            .build();
}
```

Ce que donnent ces deux chaînes, essayé :

| Appel | Réponse |
|---|---|
| connexion complète dans Chromium, puis échange du code depuis la page web | `200`, jeton reçu |
| `POST` sur une route protégée depuis la page web, avec le jeton | `201`, `X-Correlation-Id` lisible |
| la même route sans jeton | `401`, avec les en-têtes CORS |
| requête préliminaire (preflight) depuis l'origine web, puis depuis une autre | `200`, puis `403` |
| `/admin/` sans jeton | `401` |
| en-têtes de la page de connexion | ceux de Keycloak (`X-Frame-Options`, CSP), rien d'ajouté (RES-4) |

Le filtre `DedupeResponseHeader` d'une première version ne sert plus : la
gateway n'ajoute plus d'en-tête CORS sur ces chemins (DÉDUIT : il était encore
en place pendant l'essai).

**À savoir pour les deux montages A et B :**

- Le port public est **fixe** (`kubectl port-forward`, même port sur tous les
  postes). `minikube service --url` choisit un port au hasard : inutilisable.
- Téléphone : `KC_HOSTNAME` et l'émetteur de la gateway prennent l'adresse du
  poste sur le réseau local, qui change. Une seule valeur dans les `values` de
  l'umbrella, dont les deux découlent. Il n'y a qu'un émetteur à la fois : le
  web passe alors par la même adresse.
- L'appli web s'ouvre sur `http://localhost:…` : PKCE utilise l'API Web Crypto,
  que le navigateur ne donne qu'à `localhost` ou en HTTPS (DÉDUIT, non essayé).
- Keycloak ne marque ses cookies `Secure` qu'en HTTPS ou sur `localhost`. En
  HTTP sur une adresse de réseau local, la connexion depuis le téléphone reste
  **non essayée** : à faire tôt.

### 4. Realm importable

**`--import-realm`** lit les `.json` de `/opt/keycloak/data/import`. Si le realm
existe déjà, il est **ignoré** (essayé : « already exists. Import skipped »).
Changer le fichier demande donc une base vide (avec la base en `emptyDir`,
supprimer le pod suffit).

**Autre voie, non essayée : `keycloak-config-cli`** (adorsys, 6.6.0 du
24/11/2026). Un conteneur à part lit un fichier au même format et applique les
différences à un Keycloak déjà en marche, par son API d'administration. La base
peut alors garder ses données et suivre quand même un changement du realm. Son
README annonce des essais jusqu'à Keycloak 26.8.3. Il lui faut le compte
administrateur, et une exécution à chaque installation.

**Inscription des clients (GF-101), non essayée.** Keycloak a sa propre page
d'inscription. Le réglage `registrationAllowed` du realm l'ouvre, et l'import au
démarrage le lit. Un nouveau compte reçoit le rôle par défaut du realm,
`default-roles-<realm>` : c'est à lui qu'on ajoute `CUSTOMER`, et aucun autre
rôle du projet. Fermée pour l'instant : la stratégie de tests dit « Pas
d'inscription » (risques acceptés le 18/12/2026).

**Variables `${NOM}`** : remplacées par les variables d'environnement pour
l'import au démarrage, sans condition (essayé).

**Piège grave, essayé :** une variable **absente** laisse le texte `${NOM}` en
place, et ce texte **devient le mot de passe** (la connexion avec lui réussit).
Le Secret Kubernetes doit donc être obligatoire (`secretKeyRef` sans
`optional`), et jamais de valeur par défaut (`${NOM:valeur}`) pour un mot de
passe.

**Forme minimale** (essayée avec les trois utilisateurs et les deux clients) :

```json
{
  "realm": "goodfood",
  "enabled": true,
  "accessTokenLifespan": 300,
  "roles": { "realm": [ { "name": "CUSTOMER" }, { "name": "COURIER" }, { "name": "ADMIN" } ] },
  "users": [
    { "id": "<UUID fixe>", "username": "demo-client", "enabled": true,
      "email": "demo-client@example.com", "emailVerified": true,
      "firstName": "Demo", "lastName": "Client",
      "realmRoles": ["CUSTOMER"],
      "credentials": [ { "type": "password", "value": "${DEMO_USERS_PASSWORD}", "temporary": false } ] }
  ],
  "clients": [
    { "clientId": "goodfood-web", "enabled": true, "publicClient": true,
      "standardFlowEnabled": true, "directAccessGrantsEnabled": false,
      "redirectUris": ["http://localhost:5173/*"], "webOrigins": ["http://localhost:5173"],
      "attributes": { "pkce.code.challenge.method": "S256" },
      "protocolMappers": [
        { "name": "audience-order-service", "protocol": "openid-connect",
          "protocolMapper": "oidc-audience-mapper",
          "config": { "included.custom.audience": "order-service",
                      "access.token.claim": "true", "id.token.claim": "false" } }
      ] }
  ]
}
```

- `demo-livreur` (`COURIER`) et `demo-admin` (`ADMIN`) sur le même modèle.
- **`id` fixe par utilisateur** : l'import le reprend, et `sub` reste le même
  après une recréation avec une base vide (essayé). Sans lui, recréer le realm
  change `sub`, et les commandes déjà en base n'ont plus de propriétaire.
- **PKCE** : avec `"pkce.code.challenge.method": "S256"`, une connexion sans
  PKCE, ou avec la méthode `plain`, est refusée (`invalid_request`, essayé sur
  les deux clients).
- **Adresses de retour** : une variable y est remplacée à l'import
  (`"${WEB_ORIGIN}/*"`), et une adresse qui n'est pas dans la liste reçoit `400`
  (essayé).
- **Adresses du site servi par la gateway** (GF-57) : le client `goodfood-web`
  en a deux, celle du développement et l'adresse publique (D-57). Essayé le
  30/12/2026 avec Keycloak 26.8.4, derrière la gateway, par
  `LoginThroughGatewayTest` :

  ```json
  "redirectUris": ["${WEB_ORIGIN}/*", "${KC_HOSTNAME}/connexion/retour"],
  "webOrigins": ["${WEB_ORIGIN}", "${KC_HOSTNAME}"],
  "attributes": {
    "pkce.code.challenge.method": "S256",
    "post.logout.redirect.uris": "+##${KC_HOSTNAME}"
  }
  ```

  - **`KC_HOSTNAME`** porte déjà l'adresse publique pour Keycloak lui-même :
    l'import la remplace comme une autre variable, y compris dans un attribut.
    Rien de plus à régler.
  - **Une adresse exacte, pas `/*`** : l'adresse publique est aussi celle de
    l'API et de Keycloak. `/`, `/autre` et `/connexion/retour/autre` reçoivent
    `400` (essayé). Le guide de Keycloak demande des adresses aussi précises que
    possible.
  - **La déconnexion a sa propre liste**, `post.logout.redirect.uris`. Absente,
    elle reprend `redirectUris`, où la page d'accueil n'est plus : la
    déconnexion du site est alors refusée (essayé sans l'attribut). `+` garde
    les adresses de `redirectUris`, `##` sépare deux valeurs (sources).
  - **`webOrigins`** : sans `${KC_HOSTNAME}`, l'échange du code passe quand même
    (essayé), car Keycloak accepte l'origine de l'adresse qu'on lui demande
    (sources). Déclarée pour ne pas en dépendre.
  - Vu le même jour dans Minikube, dans Chromium : un onglet laissé sans rien
    faire renouvelle seul son jeton, 4 minutes après la connexion, et la
    déconnexion fait redemander le mot de passe.
- `firstName`, `lastName`, `email` : à remplir, le profil utilisateur de
  Keycloak les demande par défaut (NON VÉRIFIÉ sur ce cas : ils étaient remplis
  dans l'essai).
- Client mobile `goodfood-mobile` : mêmes réglages, `redirectUris`
  `["goodfood://*"]`, sans `webOrigins` (essayé : `goodfood://a/b` est accepté,
  un autre schéma d'URL reçoit `400`). **Expo Go ne convient pas** à la
  connexion OAuth (documentation Expo : on ne peut pas y choisir le schéma
  d'URL) : il faut un « development build » avec `"scheme"` dans `app.json`.
- **Ne pas écrire de clé `clientScopes`.** Absente, Keycloak crée tous les
  scopes par défaut, dont `basic` (qui met `sub`) et `roles` (qui met
  `realm_access`). Présente, même partielle, **rien** n'est créé (lu dans
  `RealmManager.isCreateDefaultClientScopes`). C'est pour cela que le mapper
  d'audience est posé sur chaque client.
- Essayé, contenu du token avec cette forme : `sub`, `iss` public,
  `aud` = `order-service`, `realm_access.roles` = `["CUSTOMER"]`, `azp`,
  `preferred_username`, `email`, `scope` = `openid profile email`.
- **Audience (DL-10)** : un mapper par service (`catalog-service`,
  `order-service`, …), sur les deux clients. Le jeton qu'Order transmet à
  Catalog porte alors les deux.
- **La page « compte » de Keycloak** (`/realms/goodfood/account/`) accepte la
  connexion de ces comptes, puis répond `401` (essayé le 23/12/2026). Elle veut
  un jeton dont l'audience est `account`. Or l'import crée les comptes sans le
  rôle par défaut du realm, `default-roles-goodfood`, d'où vient cette audience.
  Avec ce rôle en plus, la page répond `200`, mais le jeton de l'appli web gagne
  trois rôles et une audience dont GoodFood ne se sert pas. Laissé tel quel.
- **`admin-cli` à couper.** Keycloak ajoute ce client à chaque realm. Il est
  public, et donne un jeton contre un mot de passe (`grant_type=password`), sans
  page de connexion ni PKCE. Essayé le 23/12/2026 avec `demo-client` : `200`, un
  jeton signé par notre clé, mais sans `sub`, sans rôle ni audience d'un service.
  Avec `{ "clientId": "admin-cli", "enabled": false }` dans `clients` :
  `401 invalid_client`. L'administration passe par le realm `master` et répond
  toujours.
- **« Full scope allowed » est obsolète** depuis Keycloak 26.8.0, et sera retiré.
  Nos deux clients l'ont par défaut : Keycloak écrit un avertissement dans son
  journal quand il leur donne un jeton. Avant de monter à une version qui le
  retire, mettre `"fullScopeAllowed": false` sur chacun, et lister dans
  `scopeMappings` les rôles que leurs jetons portent (pas essayé).

**Une clé de signature fixe** (essayé). Sans elle, chaque base vide tire de
nouvelles clés, avec les effets du tableau du §3. Elle se déclare dans le realm :

```json
"components": { "org.keycloak.keys.KeyProvider": [
  { "name": "rsa-fixed", "providerId": "rsa",
    "config": { "privateKey": ["${REALM_RSA_KEY}"], "priority": ["100"],
                "enabled": ["true"], "active": ["true"], "algorithm": ["RS256"] } } ] }
```

- La variable porte la clé privée en base64 sur **une seule ligne**, sans
  en-tête. Un PEM sur plusieurs lignes empêche Keycloak de démarrer.
- Variable absente : Keycloak refuse de démarrer (`Failed to decode private
  key`). L'oubli se voit, contrairement à celui du mot de passe.
- La clé n'apparaît pas dans les journaux de Keycloak, au niveau par défaut.
- Keycloak crée seul les clés AES et HS512, à la première connexion. Il n'y a pas
  de clé de chiffrement `RSA-OAEP` ; la connexion marche sans elle.
- C'est un secret de plus (GF-67), et un secret fort : qui a cette clé peut
  fabriquer un jeton valide pour n'importe quel rôle.
- La documentation d'administration décrit le fournisseur `rsa` par la console ;
  sa forme dans un fichier d'import n'y a pas été trouvée. Le champ `privateKey`
  du realm marche aussi, mais il est marqué obsolète.

**`openssl` sur chaque poste.** Le script d'installation s'en sert pour tirer
cette clé et les mots de passe. Vérifié le 23/12/2026 :

| Poste | Version | Vu | Pas vérifié |
|---|---|---|---|
| Windows | Git pour Windows 2.56.1.2 apporte OpenSSL 4.1.0 | dans la liste de ses paquets, et `openssl.exe` dans l'archive publiée. La fonction du script passe avec cette version, sous Linux | sur un PC Windows |
| macOS | LibreSSL, sous le nom `openssl` | d'après la formule `openssl@3` d'Homebrew (fin 2022). La fonction du script passe avec LibreSSL 3.3.6, sous Linux | sur un Mac, et la version qu'il a aujourd'hui |
| Linux | OpenSSL 3.5.9 (Fedora 44) | sur un poste | les autres distributions |

**Durées** (valeurs par défaut, constatées) : access token 300 s, session
inactive 1 800 s, session au plus 10 h. Pour AUTH-6 (jeton court en test), un
realm de test avec `accessTokenLifespan` plus petit.

**Le fichier et Helm.** Un chart ne lit pas un fichier hors de son dossier
(`.Files.Get`). Le ticket place le fichier dans `infra/keycloak/`. Options :
`helm --set-file <clé>=infra/keycloak/realm-export.json` (la doc le propose ;
`cd.yml` à adapter) ; ou le fichier dans le dossier du chart, avec un renvoi
dans `infra/keycloak/README.md` (change le chemin du ticket). Un lien
symbolique pose problème sous Windows (DÉDUIT).

Une troisième façon : `infra/keycloak/` est lui-même un chart, que le chart
parapluie déclare par `file://…`. Piège essayé avec Helm 4.2.2 et 4.3.3 : après un
changement, oublier `helm dependency build` rend l'**ancien** contenu sans rien
dire, et `helm lint` comme `helm dependency list` répondent « ok ».

**Retenu : le fichier dans le chart de Keycloak.** L'option `--set-file` serait à
répéter dans chaque commande qui rend le chart, et Trivy ne l'aurait pas (D-42).

### 5. Faire tourner Keycloak

- **Version** 26.8.4 (21/12/2026), image `quay.io/keycloak/keycloak:26.8.4`
  (utilisateur 1000, 477 Mo une fois décompressée). Les correctifs de sécurité
  ne vont qu'à la version mineure courante ou à la suivante.
- **`start-dev` ou `start --optimized`** : `start-dev` construit au démarrage.
  `start --optimized` demande une image préparée par `kc.sh build`.
- **Base** : `dev-file` (défaut) suffit au POC, avec un realm recréé à chaque pod.
  La doc la réserve au développement. PostgreSQL ajoute une base, un compte et
  des sauvegardes pour des données de démonstration.
- **Ports** : 8080 (HTTP), 9000 (santé et métriques, avec
  `KC_HEALTH_ENABLED=true` et `KC_METRICS_ENABLED=true`). Essayé : `/health/ready`
  répond sur 9000 et pas sur 8080.
- **Compte de départ** : `KC_BOOTSTRAP_ADMIN_USERNAME` et
  `KC_BOOTSTRAP_ADMIN_PASSWORD`, depuis un Secret. C'est un compte temporaire.
- **Mémoire** : le tas vaut 70 % de la limite du conteneur. La doc conseille
  750 Mo au moins, 2 Go en petite production ; l'opérateur demande 1 700 Mio
  par défaut. Mesuré avec Podman sous les contraintes du cluster (1 024 Mio, 2
  CPU, lecture seule, utilisateur 1000, aucune capacité Linux), un lancement de
  chaque :

  | | Tas par défaut | `JAVA_OPTS_KC_HEAP="-Xms64m -Xmx512m"` |
  |---|---|---|
  | prêt | 15,9 s | 15,4 s |
  | au repos | 575 Mio | 500 Mio |
  | pic, après 300 connexions (dont 200 par 20 à la fois) | 641 Mio | 563 Mio |

  Jamais tué dans les deux cas. **Une limite de 1 024 Mio suffit** pour trois
  comptes de démonstration ; fixer le tas laisse environ 80 Mio de marge en plus.
- **Démarrage** mesuré sur un poste, pas dans Minikube : 8 à 17 s avec
  `start-dev`, 10 s avec l'image optimisée. Prévoir large sur le runner.
- **Probes** (manifeste officiel, port 9000) : startup `/health/started`,
  readiness `/health/ready`, liveness `/health/live`.

**Trivy bloque un système de fichiers modifiable.** Essayé : `trivy config` sur
un Deployment Keycloak avec `readOnlyRootFilesystem: false` sort `KSV-0014
(HIGH)`, niveau qui fait échouer `security.yml`. Essais en lecture seule :

| Façon | Résultat |
|---|---|
| image officielle, `start-dev` | échoue (`Read-only file system`) |
| image officielle, `start-dev`, volume modifiable sur `/opt/keycloak/lib/quarkus` (rempli depuis l'image), plus `/tmp` et `/opt/keycloak/data` | **marche** (17 s) |
| image optimisée, `start --optimized`, `/tmp` et `/opt/keycloak/data` | **marche** (10 s) |

**Trivy saute un chart qui exige une valeur.** Essayé avec Trivy 0.70.0, la
version de la CI, et la commande de `security.yml` :

| Cas | Résultat |
|---|---|
| un modèle appelle `required`, aucune valeur donnée | chart **sauté**, une erreur dans le journal, sortie `0` : le contrôle est vert sans avoir rien lu |
| la même chose avec `TRIVY_HELM_VALUES=infra/helm/values.yaml` | chart rendu, ses défauts `HIGH` font échouer le contrôle |
| `TRIVY_HELM_VALUES` avec un chemin faux | chart sauté, sortie `0` |
| un chart qui n'a besoin d'aucune valeur | mêmes défauts trouvés avec et sans l'option |

Dans `security.yml`, la variable se pose en `env:` sur chaque étape Trivy :
`trivy-action` v0.36.0 la laisse passer jusqu'à l'outil et n'a pas d'entrée prévue
pour les valeurs Helm (DÉDUIT de son `action.yaml`, de son `entrypoint.sh` et de
son README ; pas lancé sur GitHub).

Le message écrit dans `required` n'apparaît que si le `values.yaml` du chart
déclare `global: {}` ; sinon Helm s'arrête avant, sur `nil pointer`.

**Moyens de déployer :**

| Moyen | Pour | Contre |
|---|---|---|
| Chart à nous (Deployment, Service, ConfigMap) | petit, lisible, image officielle, nom de Service fixe `keycloak` | à écrire |
| Opérateur Keycloak | officiel | CRD et un pod de plus ; son chart Helm est « experimental » |
| Chart `codecentric/keycloakx` 7.4.1 (18/12/2026, Keycloak 26.8.3) | tenu à jour | tiers, beaucoup de réglages |
| Chart Bitnami | — | depuis le 28/08/2025, plus d'images versionnées gratuites (`bitnami/keycloak` n'a plus d'étiquettes ; `bitnamilegacy` figé à 26.3.3, sans correctifs). À écarter |

**Recommandation : chart à nous**, image officielle, `start-dev --import-realm`,
base `dev-file` en `emptyDir`, et un `initContainer` de la même image qui copie
`lib/quarkus` dans un `emptyDir`. Aucune image à construire ni à publier
(`cd.yml` ne construit que `services/`, `gateway/` et `apps/`). À écrire comme
limite : mode développement, base perdue quand le pod est recréé, donc sessions
perdues et, sans clé fixe (§4), clés de signature renouvelées.

**Essayé le 23/12/2026** avec Podman, tel que le chart écrit pour GF-30 le rend,
`initContainer` compris, trois lancements complets :

- premier démarrage : prêt en 14 à 15 s ; au plus 631, 641 et 788 Mio, cache de
  fichiers compris ;
- relancé sur les mêmes volumes, comme après un arrêt de Minikube : prêt en 10 à
  12 s, realm gardé (« Import skipped »), connexions toujours bonnes ;
- `/health/ready` répond sans `KC_METRICS_ENABLED` ;
- avec un quart de CPU, prêt en 128 s, dont 32 s de calcul. La sonde de démarrage
  du chart laisse 180 s ;
- **tué pendant qu'il crée sa base** (« Initializing database schema », au tout
  premier démarrage), le plus souvent il ne repart plus sur les mêmes volumes. Tué
  moins d'une seconde après cette ligne, il n'est jamais reparti (8 essais sur 8) ;
  entre 1 et 1,2 s, pas reparti 8 fois sur 20. Il s'arrête alors en code 1 (surtout
  « Failed to update database », parfois « Duplicate resource error »), et le
  relancer encore n'y change rien ; deux fois, il est resté bloqué sur « Updating
  database ». Il faut un pod neuf. Tué plus tard, pendant la création du realm
  `master` ou l'import, il repart seul en 6 s ;
- en marche normale, il a le temps de finir : la sonde `liveness` n'agit qu'une
  fois le démarrage fini, la mémoire reste sous sa limite, et la sonde de
  démarrage ne l'arrête qu'au bout de 180 s. Restent un cluster ou un PC arrêté
  pendant ce premier démarrage, ou une machine trop lente pour ces 180 s.

**Essayé aussi dans Minikube le 23/12/2026** : cluster jetable de 2 CPU et
3 072 Mio, chart installé par `infra/minikube/deploy-goodfood.sh`, un seul passage :

- premier démarrage : conteneur prêt en 14 s, 546 Mio (`kubectl top pod`) ;
- script relancé : mêmes Secrets, même pod, donc personne à reconnecter ;
- `minikube stop`, puis `start-cluster.sh` : le même pod repart avec sa base
  (« Import skipped »), Secrets inchangés ;
- les trois comptes se connectent par les deux clients, avant et après l'arrêt.

### 6. Besoins de la gateway

| Besoin | Comment | Vu |
|---|---|---|
| `/catalog/**` → Catalog sans préfixe | `StripPrefix=1` | essayé : `/catalog/restaurants` arrive en `/restaurants` |
| `/orders/**` et `/customers/*/orders` | prédicat `Path=/orders/**,/customers/*/orders` | essayé, inchangé à l'arrivée |
| `/payments/**`, `/delivery/**`, `/saga/**` | une route chacune ; préfixe à fixer avec chaque service | services pas écrits |
| `X-Correlation-Id` | pas de filtre fourni (cherché dans les sources) : un `WebFilter` avant la sécurité, qui le pose sur la requête et la réponse | essayé, présent aussi sur un `401` |
| CORS | `.cors(...)` dans la chaîne de sécurité de l'API, avec sa configuration donnée sur place, jamais par un bean `CorsConfigurationSource` (§3) ; origine lue dans la configuration | essayé |
| `Authorization` | transmis tel quel | essayé |
| `X-Forwarded-*` | sans `trusted-proxies`, ceux du client sont **retirés** et aucun n'est ajouté | essayé |
| Délais | `httpclient.connect-timeout: 2000` et `response-timeout: 10s` (Order attend Catalog 5 s) | essayé : `504` après 10,0 s quand le service ne répond pas ; s'arrête quand la réponse commence (essayé le 26/12) |
| `401` | absent, mal formé, expiré ou mauvais émetteur | essayé |
| Tolérance d'horloge | Spring 60 s (essayé : expiré de 30 s accepté, de 120 s refusé) ; .NET **5 min** par défaut : un service accepte plus longtemps que la gateway | 60 s essayé ; 5 min lu dans la source |
| Santé et métriques | `management.server.port: 8081`, `health` et `prometheus` exposés et en `permitAll` | essayé : `UP` sur 8081, rien sur 8080 |
| Rôles (GF-31) | `authorities-claim-expressions: "[realm_access][roles]"` et `authority-prefix: ROLE_` | essayé : `ROLE_COURIER` sans code |

WebFilter essayé, raccourci :

```java
@Bean
@Order(Ordered.HIGHEST_PRECEDENCE)
WebFilter correlationId() {
    return (exchange, chain) -> {
        String received = exchange.getRequest().getHeaders().getFirst("X-Correlation-Id");
        boolean usable = received != null && !received.isBlank() && received.length() <= 100;
        String correlationId = usable ? received : UUID.randomUUID().toString();
        var request = exchange.getRequest().mutate()
                .headers(headers -> headers.set("X-Correlation-Id", correlationId)).build();
        exchange.getResponse().getHeaders().set("X-Correlation-Id", correlationId);
        return chain.filter(exchange.mutate().request(request).build());
    };
}
```

La borne de 100 caractères est celle d'Order (`Messaging/CorrelationIds.cs`,
même borne que l'enveloppe des messages), qui refuse aussi les caractères de
contrôle.

Chaîne de sécurité de l'API (celle des pages de Keycloak est à part, §3) :

- CSRF coupé (jetons en en-tête, pas de cookie). Laissé actif, un `POST` sans
  jeton répond `403` au lieu de `401` (essayé) ;
- `permitAll` sur `/actuator/health/**`, `/actuator/prometheus` et la **route des
  webhooks Stripe** (AUTH-1 : seule sa signature la protège) ;
- `hasRole("COURIER")` sur les missions du livreur (`/delivery/deliveries/available`,
  `/mine` et tous les `POST` : les chemins que Delivery a retenus),
  `authenticated()` ailleurs ;
- en-têtes CORS autorisés : `Authorization`, `Content-Type`, `X-Correlation-Id`,
  et ceux que les contrats ajoutent (`Idempotency-Key` pour Order).

**Erreurs en `application/problem+json`.** Une classe qui hérite de
`AbstractErrorWebExceptionHandler` suffit, à condition de remplacer deux
comportements de Boot (essayé avec de faux services) :

| Le service derrière la gateway | Classe simple | `handle` et `logError` remplacés |
|---|---|---|
| port fermé | `503`, aucune ligne de journal | `503`, cause journalisée |
| coupe la connexion (`RST`) | **`500`, corps vide** | `503`, cause journalisée |
| ferme sans répondre | `503` | `503` |
| ne répond jamais | `504` après 10,0 s | `504`, cause journalisée |

- **`handle`** : Boot croit que la connexion coupée est celle du client, et rend
  l'erreur telle quelle. Il faut journaliser la cause, puis passer un `503` sans
  cause (Boot reconnaît la coupure à la cause la plus profonde).
- **`logError`** : à chaque `500`, Boot écrit l'adresse avec ses paramètres. Sur
  les pages de Keycloak, ils portent un code de session ou un jeton
  (`session_code`, `id_token_hint`), ce qu'interdit AUTH-4. Il faut écrire le
  chemin seul. Couper le journal de la classe de Boot ne suffit pas : la ligne
  sort alors sous `org.springframework.web.HttpLogging`.

**Contrôle d'accès dans les services (GF-31).** Order refuse déjà en `403` la
commande d'un autre client, et Catalog le rôle `COURIER` (D-13). Le `COURIER` sur
les missions du livreur est vérifié dans Delivery (branche de Lukas) **et** dans
la gateway (fait le 26/12/2026, D-43).

**WebSocket.** Un navigateur ne peut pas poser `Authorization` sur un
WebSocket : la gateway le refuserait en `401`. Et l'origine du web doit être
donnée à `spring.cloud.gateway.server.webflux.websocket.allowed-origins`, sinon
`403`. Selon le choix de Delivery : SSE ou relecture périodique (rien à faire de
plus, l'en-tête passe avec `fetch`) ; ou WebSocket avec le jeton passé
autrement (paramètre d'URL, à ne jamais journaliser, AUTH-4). Fermer la
connexion à l'expiration du jeton (AUTH-5) revient à Delivery (DÉDUIT).
Delivery a choisi SSE (branche de Lukas).

**Noms des Services.** `http://catalog-service:8080` suppose que le nom de
release contient le nom du chart. Avec l'umbrella `goodfood` de `cd.yml`, leurs
helpers donneraient `goodfood-catalog-service`, et `catalog.baseUrl` d'Order
serait faux (le README Helm de ces branches le signale). Les adresses de la
gateway viennent donc des `values`.

#### Suivi de livraison en temps réel (GF-32)

Essayé le 26/12/2026 sur un PC : le vrai Delivery (branche de Lukas, commit
`c39b199`), avec une vraie MongoDB, derrière la vraie gateway. Processeur et
mémoire limités comme dans leurs charts ; un faux Keycloak, dont on règle la
lenteur ; pas de RabbitMQ.

**Le délai ne coupe pas un flux ouvert.** `NettyRoutingFilter` l'applique à
l'arrivée des en-têtes, pas au corps. Vu : flux silencieux pendant 16 s, puis
MongoDB figée pendant 15 s ; le flux reprend sur la même connexion.

**Combien de temps Delivery met-il à commencer sa réponse ?**

| Cas | Réponse |
|---|---|
| une ouverture à la fois (200) | 7 ms en médiane, 58 ms au plus |
| Delivery ou la gateway viennent de démarrer | 0,3 s au plus |
| 50, 200, puis 500 ouvertures en même temps | 0,2 s, 0,7 s, puis 1,7 s au plus ; aucune refusée |
| Keycloak met 4 s à donner ses clés | `200` après 4,0 s |
| Keycloak muet | `503` après 5,0 s, le délai que Delivery lui laisse |
| MongoDB arrêtée | `503` après 3,4 s |
| Keycloak met 4,8 s, et MongoDB est arrêtée | `503` après 7,8 s : le plus long mesuré, sauf MongoDB figée |
| MongoDB figée (elle ne ferme pas ses connexions) | `504` de la gateway après 10,0 s ; appelé directement, Delivery répond `503` après 33 s |

- **Pourquoi garder 10 s** : plus court que 8 s, la gateway cacherait le `503` de
  Delivery, qui nomme la cause, derrière son `504`. Sans délai, une MongoDB figée
  ferait attendre le client une demi-minute.
- **Ailleurs**, le délai par défaut va de 15 à 125 s, ou n'existe pas (Istio,
  Traefik, HAProxy), et ne mesure pas partout la même chose. Heroku compte aussi
  jusqu'au début de la réponse : 30 s. NGINX (60 s) compte un silence, Envoy
  (15 s) la réponse entière : il couperait un flux. Nielsen Norman Group situe à
  10 s la limite de l'attention d'une personne.
- **Ce qui plaide pour moins de 10 s** : Amazon conseille de partir du temps
  mesuré du service, et Google juge mauvais un délai de plusieurs ordres de
  grandeur au-dessus du temps moyen. 10 s font environ 1 400 fois nos 7 ms. À
  revoir avec les mesures du cluster.
- **Réponse à 15 s** (MongoDB figée 15 s, puis remise en marche) : le client a
  reçu `504` à 10 s, la réponse tardive de Delivery est perdue. Rouvert tout de
  suite, le flux répond `200` dès que MongoDB revient ; son premier message est
  l'état actuel (`DÉDUIT` du code de Delivery).
- **Même endroit, heure plus récente** : c'est un nouveau message. Sans position
  envoyée, il n'y a que le signe de vie de Delivery (15 s).
- La gateway lit elle aussi les clés de Keycloak, avant d'appeler le service : ce
  temps s'ajoute au délai (11,2 s mesurées, avec un Keycloak à 4 s et MongoDB
  arrêtée).
- **Service qui coupe en plein flux** : le client voit une connexion coupée, pas
  une fin propre (test `RoutingTest`). Le journal de la gateway garde alors deux
  lignes `ERROR` sans `correlationId`.
- `streaming-media-types` réglé sur un autre type : chaque message passe quand
  même tout de suite. Le test ne dépend donc pas de ce réglage.

### 7. Tests

| Façon | Prouve | Ne prouve pas | Coût |
|---|---|---|---|
| `mockJwt()` avec `WebTestClient` | les règles d'accès par rôle, le routage | la signature, l'expiration, l'émetteur, ni que `Authorization` est transmis (essayé : absent à l'arrivée) | secondes |
| Token signé par une clé de test et JWKS local | AUTH-1 entier : absent, mal signé, expiré, mauvais émetteur | la forme des tokens de Keycloak | secondes (essayé) |
| Testcontainers avec Keycloak | le fichier realm s'importe, les trois utilisateurs, rôles, `aud`, `sub` | le montage des adresses dans le cluster | image à tirer, puis 14 à 17 s (essayé le 25/12/2026, GF-29, avec la connexion à travers la gateway) |

- **Recommandation** : clé locale pour la gateway, `mockJwt()` pour les règles
  de rôle, **un** test Testcontainers pour le fichier realm (GF-30).
- Versions : Testcontainers 2.0.5 (géré par Boot ; les modules ont changé de
  nom, par exemple `testcontainers-junit-jupiter`),
  `com.github.dasniko:testcontainers-keycloak` 4.4.1 (préciser l'image
  `26.8.4`).
- Faux services : le `HttpServer` du JDK a suffi à l'essai. Sinon
  `org.wiremock:wiremock-standalone` 3.13.3 (la 4.0 est en bêta) ou
  `com.squareup.okhttp3:mockwebserver3` 5.5.1.
- Deux pièges essayés : `mockJwt()` demande l'environnement simulé
  (`@SpringBootTest` sans `webEnvironment`, `@AutoConfigureWebTestClient` de
  `org.springframework.boot.webtestclient.autoconfigure`) ; dans ce mode, une
  requête préliminaire CORS demande une URL absolue, sinon `403`.
- Mettre `management.server.port=` (vide) dans les tests pour interroger
  `health` sur le port principal.

### 8. CI au premier module Java

**`ci.yml`** : `detect-modules.sh` voit `gateway/spring-cloud-gateway` dès son
`pom.xml`. Le job installe Temurin 21 avec cache Maven, puis lance
`mvn -B --no-transfer-progress verify` (le Maven du runner, pas de wrapper).
Rapports `surefire-reports` publiés. Pas de lint ni de couverture JaCoCo tant
que le `pom.xml` ne les ajoute pas.

**Linter essayé : SpotBugs** (`com.github.spotbugs:spotbugs-maven-plugin`
4.10.5.0, but `check`). Il lit du Java 21, ne trouve rien dans la gateway
d'essai et ajoute environ 2 s à ce petit module. Au seuil par défaut, il arrête
le build sur un `==` entre deux `String` reçues en paramètre, mais pas entre un
champ et une variable ; au seuil `Low`, il arrête les deux.

**`sonar.yml` échouera** (DÉDUIT de la doc et de la configuration, non lancé).
Il analyse tout le dépôt avec la CLI, sans compiler. La doc Java de Sonar rend
`sonar.java.binaries` obligatoire et dit que l'analyse échoue pour un projet de
plus d'un fichier `.java` sans les `.class`. Ni `sonar-project.properties` ni
`sonar.yml` ne le donnent. Or `sonar` est un contrôle attendu sur les PR.
Options :

1. dans `sonar.yml`, Temurin 21, `mvn -B verify` sur la gateway avec JaCoCo, puis
   `sonar.java.binaries=gateway/spring-cloud-gateway/target/classes` et le
   rapport de couverture. Petit, à étendre à Notification. Compiler sans lancer
   les tests ne suffit pas : la quality gate demande 80 % de couverture sur le
   code neuf dès 20 lignes, et sans rapport la couverture est nulle ;
2. la cible de [sonar.md](../sonar.md) : un projet Sonar par module avec
   `sonar-maven-plugin` (5.9.0.7382), et `gateway/**` exclu de l'analyse commune.
   Demande de créer le projet dans SonarQube Cloud (GF-74) ;
3. exclure `gateway/**` en attendant : la gateway n'est plus analysée.

**Recommandation : 1 dans la PR du premier module**, puis 2 avec GF-74.

L'option 1 est en place depuis la gateway (GF-28). Depuis GF-29, `sonar.yml` ne
fait plus que compiler : le rapport de couverture vient du job `build` de
`ci.yml`, dans le même run.

**Image.** `cd.yml` ne construit que les modules qui ont un `Dockerfile` : des
buildpacks demanderaient de changer le workflow. Dockerfile en deux étapes,
essayé : démarre en lecture seule avec `/tmp`, prêt en 1,6 s, 207 Mio sous une
limite de 512 Mio, image de 273 Mo.

```dockerfile
FROM maven:3.9-eclipse-temurin-21 AS build
WORKDIR /src
COPY pom.xml ./
RUN mvn -B -q --no-transfer-progress dependency:go-offline
COPY src/ src/
RUN mvn -B -q --no-transfer-progress -DskipTests package && cp target/*.jar application.jar \
 && java -Djarmode=tools -jar application.jar extract --layers --destination extracted

FROM eclipse-temurin:21-jre-alpine
RUN apk upgrade --no-cache
WORKDIR /app
COPY --from=build /src/extracted/dependencies/ ./
COPY --from=build /src/extracted/spring-boot-loader/ ./
COPY --from=build /src/extracted/snapshot-dependencies/ ./
COPY --from=build /src/extracted/application/ ./
USER 10001:10001
EXPOSE 8080 8081
ENTRYPOINT ["java", "-jar", "application.jar"]
```

L'image de base compte, car `cd.yml` bloque sur une faille `CRITICAL` ou `HIGH`
corrigée. Scan du 22/12/2026 :

| Base | Failles `CRITICAL`/`HIGH` corrigeables |
|---|---|
| `eclipse-temurin:21-jre-alpine` telle quelle | 19 (busybox, openssl, sqlite) |
| la même avec `apk upgrade --no-cache` | 0 |
| `eclipse-temurin:21-jre-noble` | 2 |
| `gcr.io/distroless/java21-debian13:nonroot` | 0 |

Le 25/12/2026, la base seule est encore refusée (`busybox`, `libssl3`,
`libcrypto3`) et l'image complète de la gateway, avec `apk upgrade`, a 0 faille.
Distroless est l'autre bon choix (non essayé avec la gateway).

### 9. La gateway dans Minikube

**Essayé le 25/12/2026** (GF-29) : cluster jetable, chart installé par
`infra/minikube/deploy-goodfood.sh`, avec Keycloak, Catalog, Order et Payment
construits depuis la branche. Tout passe par `http://localhost:8080`, avec la
commande `port-forward` que le script affichait alors. Depuis GF-68, il affiche
`minikube tunnel`, et le Service de la gateway est un `LoadBalancer`
([recherche](kubernetes-autoscaling.md)).

| Essai | Résultat |
|---|---|
| connexion des trois comptes, par le client web et le client mobile | réussie, `iss` = `http://localhost:8080/realms/goodfood` |
| `demo-client` lit les restaurants, commande, relit sa commande | `200`, `201`, `200` |
| `demo-livreur` lit cette commande | `403`, rendu par Order |
| sans jeton ; signature abîmée | `401` les deux fois |
| `/admin/`, le realm `master` | `401` sans jeton, `404` avec |
| cinq chemins piégés (`..`, `%2e%2e`, `..%2f`) sous `/realms/goodfood/` et `/resources/` | `400` |
| Saga et Delivery, pas installés | `503`, les autres routes marchent |
| Services du cluster | tous en `ClusterIP` : rien d'ouvert sans la commande |
| le site web de la PR #68 (`b0b2905`), sans une ligne changée, dans Chromium | connexion, panier, commande affichée, aucune erreur dans la console |
| Keycloak arrêté | un jeton déjà donné passe ; la page de connexion rend `503` ; la gateway reste prête |
| Keycloak recréé deux fois de suite, un appel par seconde vers Catalog avec le même jeton | 40 appels, 40 fois `200`, en 41 s |
| pod de la gateway supprimé | la commande `port-forward` ne sert plus ; relancée, le même jeton passe, 8 s en tout |

Mémoire au repos (`kubectl top pod`) : 165 à 187 Mio pour la gateway, 522 à
552 Mio pour Keycloak.

Quatre pièges vus pendant ces essais :

- **Dans Kubernetes, Spring croit les en-têtes `X-Forwarded-*` de l'appelant.** Il
  reconnaît la plateforme à ses variables d'environnement et suppose un proxy
  devant lui. Sur le cluster, `Origin: http://evil.example` avec
  `X-Forwarded-Host: evil.example` passait le contrôle CORS (`401` au lieu de
  `403`) ; le jeton restait exigé. Un site web n'aurait pas pu s'en servir : le
  navigateur demande d'abord la permission d'envoyer cet en-tête, et la gateway la
  refuse (`403`). Hors du cluster, rien ne se voyait. Corrigé par
  `server.request.header.forwarded.strategy: none`, ce que la doc de Spring Boot
  conseille sans proxy. Les tests qui partent de `GatewayTest` tournent maintenant
  avec `spring.main.cloud-platform=kubernetes`.
- **`apk upgrade` et le cache de la CD.** `cd.yml` garde les couches d'un run à
  l'autre (`type=gha`). Celle d'`apk upgrade` y resterait tant que l'image de base
  ne change pas, avec d'anciens correctifs, et Trivy refuserait un jour l'image
  (DÉDUIT). `no-cache-filters: runtime` refait cette étape à chaque build ; essayé
  sur un poste avec `--no-cache-filter runtime` : `apk upgrade` se relance, Maven
  reste en cache.
- **`OPTIONS` vers Keycloak.** Avant certains appels, un navigateur demande la
  permission par une requête `OPTIONS`. La gateway y répond elle-même, sans
  permission, et Keycloak ne la reçoit pas. Une page web ne peut donc pas appeler
  `userinfo`. La connexion et l'échange du code ne la demandent pas : ils passent.
- **Chromium 156 et une page fabriquée par Playwright** (`route.fulfill`) : elle
  ne peut pas appeler `localhost` (« Permission was denied for this request to
  access the `loopback` address space »). Servir la page depuis un vrai petit
  serveur HTTP.

### Retenu pour GF-30, le 23/12/2026

- **Adresses** : le montage B, tout par la gateway (§3), sur le port fixe 8080,
  écrit une seule fois dans `infra/helm/values.yaml` (D-41).
- **Déploiement de Keycloak** : un chart à nous, l'image officielle, `start-dev`
  et un `initContainer` (§5, D-42).
- **Ce que Keycloak garde quand son pod est recréé** : une clé de signature fixe
  dans un Secret, base vide (§3 et §4). Plus aucun refus de jeton, il reste une
  reconnexion (D-42, limite DL-40).
- **Emplacement du fichier realm** : dans le chart de Keycloak (§4, D-42).
- **Audience** : un mapper par service sur les deux clients (§4). La gateway
  vérifie la sienne depuis GF-29. Reste à le faire dans les services, avec leur
  auteur (DL-10).

### Points à décider

| Point | Recommandation |
|---|---|
| WebFlux ou WebMVC | WebFlux (§2) |
| Jeton pour les tests après déploiement (RES-4, ZAP) | un troisième client, confidentiel ou avec `directAccessGrantsEnabled`, réservé au test ; les clients web et mobile gardent PKCE seul |
| Mobile | « development build » Expo, pas Expo Go. Dépassé depuis le 30/12 : l'appli est faite avec Capacitor ([recherche](mobile-app-stack.md)) |
| Sonar | option 1, tests et couverture compris, puis 2 (§8) |
| Canal temps réel de Delivery | SSE ou relecture périodique, plutôt que WebSocket (§6) ; à fixer avec son auteur |

## Sources

Lues le 22/12/2026.

- Versions : https://repo1.maven.org/maven2/ (métadonnées et POM de
  `spring-boot-starter-parent`, `spring-boot-dependencies` 4.2.1,
  `spring-cloud-dependencies` 2026.0.1) ;
  https://api.spring.io/projects/spring-boot/generations,
  `/spring-cloud/generations`, `/spring-cloud-gateway/generations` ; exigences
  système de Spring Boot v4.2.1 ; notes de version Spring Cloud 2026.0 (wiki de
  `spring-cloud/spring-cloud-release`).
- Gateway : documentation et sources de `spring-cloud/spring-cloud-gateway`,
  étiquette `v5.1.1` (`starter.adoc`, `cors-configuration.adoc`,
  `httpheadersfilters.adoc`, `http-timeouts-configuration.adoc`,
  `websockets.adoc`, `global-filters.adoc`, `spring-security.adoc`,
  `GatewayAutoConfiguration.java`, `GatewayMvcProperties.java`).
- Spring Security 7.2.1 (`reactive/oauth2/resource-server/jwt.adoc`,
  `JwtDecoderProviderConfigurationUtils.java`) et Spring Boot 4.2.1
  (`ReactiveJwtDecoderConfiguration.java`, `OAuth2ResourceServerProperties.java`).
- .NET : `Validators.cs` et `TokenValidationParameters.cs` de
  `AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet`, branche
  `dev` ; `BaseConfigurationManager.cs` et `ConfigurationManager.cs` de la version
  8.19.2 (relecture des clés).
- En-têtes `X-Forwarded-*`, lus le 25/12/2026 : `CloudPlatform.java`,
  `ServerPropertyAdapters.java` et la page « Deploying to the Cloud » de
  `spring-projects/spring-boot` ; nom du réglage dans les métadonnées de
  `spring-boot-web-server` 4.2.1. `no-cache-filters` : README de
  `docker/build-push-action`.
- Erreurs : `AbstractErrorWebExceptionHandler.java` (Spring Boot 4.2.1) et
  `DisconnectedClientHelper.java` (Spring Framework 7.1.1).
- Suivi en temps réel, lus le 26/12/2026 : `NettyRoutingFilter.java`,
  `NettyWriteResponseFilter.java` et `GatewayProperties.java` de
  `spring-cloud/spring-cloud-gateway`, étiquette `v5.1.1`.
- Délais d'attente ailleurs, lus le 26/12/2026 :
  [Heroku](https://devcenter.heroku.com/articles/request-timeout),
  [NGINX](https://nginx.org/en/docs/http/ngx_http_proxy_module.html),
  [Envoy](https://www.envoyproxy.io/docs/envoy/latest/faq/configuration/timeouts),
  [Istio](https://istio.io/latest/docs/tasks/traffic-management/request-timeouts/),
  [Traefik](https://doc.traefik.io/traefik/reference/routing-configuration/http/load-balancing/serverstransport/),
  [HAProxy](https://docs.haproxy.org/3.0/configuration.html),
  [Cloudflare](https://developers.cloudflare.com/support/troubleshooting/http-status-codes/cloudflare-5xx-errors/error-524/)
  (125 s),
  [Amazon Builders' Library](https://aws.amazon.com/builders-library/timeouts-retries-and-backoff-with-jitter/),
  [Google SRE Book](https://sre.google/sre-book/addressing-cascading-failures/),
  [Nielsen Norman Group](https://www.nngroup.com/articles/response-times-3-important-limits/).
- Clé fixe : `docs/documentation/server_admin/topics/realms/keys.adoc` et
  `RealmRepresentation.java` de `keycloak/keycloak`, étiquette `26.8.4`.
- Realm appliqué par un outil : README (« Compatibility with Keycloak ») et
  versions de https://github.com/adorsys/keycloak-config-cli, lus le 23/12/2026.
- Inscription : `proc-enabling-user-registration.adoc`,
  `DefaultExportImportManager.java` (`importRealm`) et notes de version 13.0.0
  (« Default roles processing improvement ») de `keycloak/keycloak`, étiquette
  `26.8.4`, lus le 23/12/2026.
- Page « compte » : `AccountLoader.java`, `DefaultExportImportManager.java`
  (`createUser`) et `JpaUserProvider.java` (`addUser`) de `keycloak/keycloak`,
  étiquette `26.8.4`, lus le 23/12/2026.
- Adresses de retour et de déconnexion : `OIDCAdvancedConfigWrapper.java`
  (`getPostLogoutRedirectUris`), `DefaultCors.java` (`checkOrigin`) et
  `docs/documentation/server_admin/topics/threat/redirect.adoc` de
  `keycloak/keycloak`, étiquette `26.8.4`, lus le 30/12/2026.
- « Full scope allowed » : `docs/documentation/upgrading/topics/changes/changes-26_8_0.adoc`
  et `RealmRepresentation.java` (`scopeMappings`) de `keycloak/keycloak`,
  étiquette `26.8.4`, lus le 23/12/2026.
- `openssl`, le 23/12/2026 : version
  [2.56.1.2 de Git pour Windows](https://github.com/git-for-windows/git/releases/tag/v2.56.1.windows.2)
  (archive `PortableGit`, ouverte sans la lancer) et
  `versions/package-versions-2.56.1.2.txt` de `git-for-windows/build-extra` ;
  la formule `openssl@3` dans `Formula/` de `Homebrew/homebrew-core`, commit
  `b2da158` (« macOS provides LibreSSL »).
- Trivy : `action.yaml`, `entrypoint.sh` et README de `aquasecurity/trivy-action`,
  commit `ed142fd` (v0.36.0).
- Keycloak, étiquette `26.8.4` de `keycloak/keycloak` : guides `hostname`,
  `reverseproxy` (chemins à exposer), `importExport`, `containers`, `db`,
  `management-interface`, `SECURITY.md` ; `OIDCWellKnownProvider.java`,
  `ExportImportManager.java`, `AbstractFileBasedImportProvider.java`,
  `RealmManager.java`, `SecureContextResolver.java`,
  `DefaultExportImportManager.java`. Manifeste officiel :
  https://github.com/keycloak/keycloak-quickstarts/blob/main/kubernetes/keycloak.yaml
- Charts : https://github.com/codecentric/helm-charts (`charts/keycloakx`) ;
  https://github.com/bitnami/containers/issues/83267 et les étiquettes sur
  Docker Hub.
- Helm : https://helm.sh/docs/chart_template_guide/accessing_files/
- Sonar : https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/languages/java
  et la page « Introduction to quality gates » de la même documentation.
- SpotBugs : `maven-metadata.xml` de `spotbugs-maven-plugin` sur Maven Central.
- Outils des essais : Chromium 156.0.8078.79, Trivy 0.70.0, Helm 4.2.2, Podman.
- Expo : https://docs.expo.dev/versions/latest/sdk/auth-session/ et le guide
  d'authentification (`expo/expo`, `docs/pages/guides/authentication.mdx`).

## Limites

- Les essais dans Minikube (§5 et §9) viennent d'un seul poste, sous Linux. La CD
  installe aussi Keycloak, les services et la gateway sur un cluster neuf (run
  [51816210735](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51816210735),
  25/12/2026) : tous les pods sont prêts, mais elle ne s'y connecte pas.
- Non essayés : téléphone, Windows, Firefox et Safari (seul Chromium l'a été),
  WebSocket, webhooks.
- Le délai de 10 s est provisoire : mesuré avec Delivery seul et sur un PC. À
  refaire dans le cluster avec tous les services, quand Delivery sera dans `dev`.
  Le suivi n'a pas encore été lu dans un navigateur.
- Non essayés non plus : Order après deux recréations de Keycloak (Catalog l'a
  été, §9), et ce qu'écrit le journal quand le client part avant la réponse (il
  passerait par le `503` du §6, DÉDUIT). S'il quitte un flux ouvert, aucune ligne
  d'erreur (vu le 26/12, plus de 1 000 fois).
- Les durées et la mémoire viennent d'un poste, un seul lancement à chaque fois,
  pas du nœud Minikube, sauf celles des essais dans Minikube (§5 et §9).
- Les scans d'images changent chaque jour : revoir au moment de la PR.

## Pourra resservir pour

GF-28, GF-29, GF-30, GF-31, GF-32, GF-65 (umbrella), GF-67 (Secrets), GF-71
(contrats), GF-74 (Sonar), GF-80 (HPA), la connexion web et mobile (AUTH-6),
Notification.
