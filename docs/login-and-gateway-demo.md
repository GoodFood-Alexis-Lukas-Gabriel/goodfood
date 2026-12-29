# Montrer la connexion et la gateway

Ce parcours montre, dans un terminal, qu'il faut se connecter pour se servir de GoodFood, et que chacun n'y fait que ce que
son rôle permet. Il sert à la démonstration, et à vérifier son installation.

Trois mots reviennent :

- la **gateway** : la seule porte d'entrée de GoodFood ; le site et l'appli mobile n'appellent qu'elle ;
- **Keycloak** : le serveur de connexion, qui connaît les comptes et leurs rôles ;
- le **jeton** : le texte signé que Keycloak donne à la connexion, et que l'appli envoie avec chaque requête. Il dit qui est
  la personne et quel est son rôle.

## Préparer

1. [Démarrer le cluster](../infra/minikube/README.md#démarrer), [déployer GoodFood](../infra/minikube/README.md#déployer),
   puis [l'ouvrir](../infra/minikube/README.md#ouvrir-goodfood). Garder ce terminal ouvert.
2. Dans un autre terminal, à la racine du dépôt (Git Bash sous Windows), coller :

   ```bash
   goodfood=http://localhost:8080
   client_token="$(bash infra/keycloak/print-demo-token.sh demo-client)"
   courier_token="$(bash infra/keycloak/print-demo-token.sh demo-livreur)"
   ```

Le [script](../infra/keycloak/print-demo-token.sh) se connecte à la place du navigateur et rend le jeton du compte. **Un jeton
vaut 5 minutes.** Quand la gateway répond « Jeton refusé », recoller les deux dernières lignes. Ne pas afficher un jeton
devant un public : qui l'a peut agir à la place de la personne jusqu'à sa fin.

Pour montrer la page de connexion elle-même, suivre
[Obtenir un jeton à la main](../gateway/spring-cloud-gateway/README.md#obtenir-un-jeton-à-la-main), qui passe par le
navigateur.

## 1. Sans jeton, rien ne passe

```bash
curl -i "$goodfood/catalog/restaurants"
```

Réponse : `401`, « Authentification requise ». La gateway refuse la requête sans la transmettre à Catalog.

## 2. Ce que dit le jeton

```bash
jq -Rr 'split(".")[1] | gsub("-"; "+") | gsub("_"; "/") | @base64d | fromjson
  | {preferred_username, roles: .realm_access.roles, aud, iss, sub}' <<<"$client_token"
```

On y lit le compte, son rôle (`CUSTOMER`), les services auxquels le jeton est destiné (`aud`), qui l'a émis (`iss`) et
l'identifiant du client (`sub`). Tout le monde peut lire un jeton ; personne ne peut le changer, car sa signature ne
correspondrait plus (étape 4).

## 3. Passer une commande

Le client lit les restaurants, puis la carte du premier (`jq -j` rend la valeur sans fin de ligne, que Windows écrirait
autrement) :

```bash
restaurant_id="$(curl -s "$goodfood/catalog/restaurants" -H "Authorization: Bearer $client_token" | jq -j '.[0].id')"
menu="$(curl -s "$goodfood/catalog/restaurants/$restaurant_id/menu" -H "Authorization: Bearer $client_token")"
jq -r '.[] | "\(.name) : \(.price) €\(if .isAvailable then "" else ", indisponible" end)"' <<<"$menu"
```

Il commande deux fois le premier plat disponible :

```bash
request_id="demo-$RANDOM"
order_key="$(openssl rand -hex 16 | tr -d '\r')"
basket="$(jq --arg restaurant "$restaurant_id" '{
  restaurantId: $restaurant,
  items: [{menuItemId: (map(select(.isAvailable))[0].id), quantity: 2}],
  deliveryAddress: {street: "8 place du Theatre", postalCode: "59800", city: "Lille", country: "FR"}
}' <<<"$menu")"

curl -i "$goodfood/orders" -H "Authorization: Bearer $client_token" -H "Content-Type: application/json" \
  -H "Idempotency-Key: $order_key" -H "X-Correlation-Id: $request_id" -d "$basket"
```

Réponse : `201`, avec le total calculé par Order à partir des prix de Catalog.

**Relancer la dernière commande, `curl`, sans rien changer** : la réponse est `200`, avec le même `id`. C'est le double clic
sur « Commander » : la clé `Idempotency-Key` est la même, donc Order rend la commande déjà créée au lieu d'en créer une autre.

## 4. Ce qui est refusé

Retenir d'abord la commande, avec la même clé :

```bash
order_id="$(curl -s "$goodfood/orders" -H "Authorization: Bearer $client_token" -H "Content-Type: application/json" \
  -H "Idempotency-Key: $order_key" -d "$basket" | jq -j .id)"
```

| Ce qu'on essaie | Commande | Réponse | Qui refuse |
|---|---|---|---|
| Un jeton dont on a changé la signature | `curl -i "$goodfood/orders/$order_id" -H "Authorization: Bearer ${client_token%????????}AAAAAAAA"` | `401`, « Jeton refusé » | La gateway |
| Un livreur lit la commande d'un client | `curl -i "$goodfood/orders/$order_id" -H "Authorization: Bearer $courier_token"` | `403` | Order |
| Un client liste les commandes d'un autre | `curl -i "$goodfood/customers/un-autre-client/orders" -H "Authorization: Bearer $client_token"` | `403`, « Accès refusé » | Order |
| Un client demande les missions d'un livreur | `curl -i "$goodfood/delivery/deliveries/mine" -H "Authorization: Bearer $client_token"` | `403`, « Accès refusé » | La gateway |
| Quelqu'un cherche la console de Keycloak | `curl -i "$goodfood/admin/" -H "Authorization: Bearer $client_token"` | `404`, « Route inconnue » | La gateway |
| Un site inconnu appelle l'API depuis un navigateur | `curl -i "$goodfood/catalog/restaurants" -H "Origin: http://site-inconnu.example" -H "Authorization: Bearer $client_token"` | `403`, réponse vide | La gateway |

À comparer avec la même lecture par son propriétaire, qui réussit (`200`) :

```bash
curl -i "$goodfood/orders/$order_id" -H "Authorization: Bearer $client_token"
```

La gateway vérifie le jeton de toutes les requêtes de l'API, sauf les messages de Stripe : Payment vérifie leur signature. Elle
laisse à chaque service les règles que lui seul connaît, comme « cette commande est-elle à ce client ? ». Catalog et Order
vérifient aussi le jeton de leur côté : passer à côté de la gateway n'ouvrirait rien.

## 5. Suivre la commande d'un service à l'autre

La commande de l'étape 3 portait un identifiant, `X-Correlation-Id`. La gateway l'écrit dans son journal, Order le met dans le
message RabbitMQ qui annonce la commande, et Notification l'écrit en traitant ce message :

```bash
source infra/minikube/cluster-settings.sh
minikube kubectl -p "$GOODFOOD_MINIKUBE_PROFILE" -- --context "$GOODFOOD_MINIKUBE_PROFILE" -n "$GOODFOOD_NAMESPACE" \
  logs -l 'app.kubernetes.io/name in (spring-cloud-gateway, notification-service)' --tail=-1 |
  grep "\"$request_id\"" | jq -r '"\(.["@timestamp"])  \(.service.name) : \(.message)"' | sort
```

On voit les deux envois à la gateway, le premier en `201` et le second en `200`, et un seul e-mail : le double clic n'a rien
doublé. C'est ainsi qu'on cherche une panne : la réponse d'une requête en échec porte aussi cet identifiant.

## Si une étape ne donne pas la réponse attendue

| Ce qu'on voit | À faire |
|---|---|
| Le script dit que la page de connexion ne répond pas | Le tunnel est fermé, ou le port 8080 est déjà pris : [Ouvrir GoodFood](../infra/minikube/README.md#ouvrir-goodfood) |
| `401`, « Jeton refusé », sur une requête qui passait | Les 5 minutes sont passées : recoller les deux lignes des jetons |
| `503` | Le service demandé ne répond pas, ou n'est pas dans la branche installée. Les pods : [Si le déploiement échoue](../infra/minikube/README.md#si-le-déploiement-échoue) |
| Une autre erreur | [Les erreurs de la gateway](../gateway/spring-cloud-gateway/README.md#erreurs), et comment en trouver la cause |

Le parcours s'arrête à la commande créée, mais la commande, elle, continue. La Saga demande son paiement, et le Mock, notre
simulateur, répond : accepté, la commande passe à `PAID`, puis à `DELIVERY_PENDING` dès que Delivery a créé la mission ;
refusé, elle passe à `CANCELLED`. Relire la commande, comme à la fin de l'étape 4, montre ce statut. Le
[test de parcours complet](../tests/end-to-end/README.md) contrôle les deux cas.
