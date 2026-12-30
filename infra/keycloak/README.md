# Keycloak : se connecter à GoodFood

Keycloak est le serveur de connexion. On tape son mot de passe sur sa page, jamais dans nos applis. Il
donne alors à l'appli un **jeton** : un texte signé, valable 5 minutes, qui dit qui est connecté et avec
quel rôle. L'appli envoie ce jeton à chaque appel : la gateway le vérifie, puis chaque service le vérifie à
son tour.

[`deploy-goodfood.sh`](../minikube/README.md#déployer) installe Keycloak avec les services. La page de
connexion passe par la gateway, à la même adresse que le reste de GoodFood :
[comment l'ouvrir](../minikube/README.md#ouvrir-goodfood). Les raisons de ces choix sont dans le
[livret](../../docs/livret-scrum.md), D-41 et D-42.

## Où est quoi

| Quoi | Où |
|---|---|
| Les rôles, les comptes, et les applis qui ont le droit de connecter quelqu'un. Keycloak appelle cet ensemble un *realm* ; le nôtre s'appelle `goodfood` | [`realm-export.json`](../helm/charts/keycloak/realm-export.json), dans le chart de Keycloak : Helm ne lit pas un fichier rangé ailleurs |
| La version de Keycloak, sa mémoire et ses sondes | [`values.yaml`](../helm/charts/keycloak/values.yaml), dans le même chart |
| L'adresse publique de la connexion, et celle du site en développement | `global`, dans [`infra/helm/values.yaml`](../helm/values.yaml) |
| Les mots de passe, et la clé qui signe les jetons | Trois Secrets du cluster, que le script tire au hasard au premier lancement |

La base de Keycloak part avec son pod. Un pod neuf refait tout à partir du realm et des Secrets : un compte
ou un réglage ajouté à la main disparaît, et chacun se reconnecte une fois. Cette base survit en revanche à
un redémarrage du conteneur ou du PC, et ce qu'on a ajouté à la main avec elle.

## Avant de lancer les commandes suivantes

Coller une fois dans le terminal
[les lignes qui donnent `cluster_kubectl`](../data/README.md#avant-de-lancer-les-commandes-suivantes).

## Les comptes de démonstration

| Compte | Rôle |
|---|---|
| `demo-client` | `CUSTOMER` |
| `demo-livreur` | `COURIER` |
| `demo-admin` | `ADMIN` |

Les trois ont le même mot de passe, différent sur chaque cluster. L'afficher :

```bash
cluster_kubectl get secret keycloak-demo-users -o jsonpath='{.data.password}' | base64 -d; echo
```

Pour appeler l'API depuis un terminal, un script se connecte et rend le jeton du compte. GoodFood doit être
[ouvert](../minikube/README.md#ouvrir-goodfood) :

```bash
client_token="$(bash infra/keycloak/print-demo-token.sh demo-client)"
```

Le [parcours de démonstration](../../docs/login-and-gateway-demo.md) s'en sert pour montrer ce que chaque
compte peut faire.

Personne ne peut créer un autre compte : l'inscription est fermée.

## Ouvrir la console d'administration

Elle montre les comptes et qui est connecté, et permet de corriger un compte pendant un essai. La gateway
ne la publie pas : il faut un tunnel direct vers Keycloak, sur le port 8080 du PC, celui dont GoodFood se
sert aussi. **Arrêter d'abord la commande qui ouvre GoodFood.** Après, fermer le tunnel de la console **avant**
de la relancer : le port encore pris, elle dirait qu'elle a démarré, et GoodFood ne répondrait pas.

La première commande affiche le mot de passe de la console, la seconde ouvre le tunnel, qui n'écoute que sur
ce PC ; garder le terminal ouvert :

```bash
cluster_kubectl get secret keycloak-admin -o jsonpath='{.data.password}' | base64 -d; echo
cluster_kubectl port-forward svc/keycloak 8080:8080
```

Puis aller sur `http://localhost:8080/admin`, avec le compte `admin`, et choisir `goodfood` dans *Manage
realms*. Un autre port ne marche pas : Keycloak écrit `http://localhost:8080` dans ses pages et dans ses
jetons.

Ce qu'on change ici disparaît avec le pod. Pour le garder, l'écrire dans le realm.

## Changer le realm

Modifier [`realm-export.json`](../helm/charts/keycloak/realm-export.json), puis relancer le script :

```bash
bash infra/minikube/deploy-goodfood.sh
```

Keycloak redémarre pour lire le fichier. Pendant ce temps, une quinzaine de secondes à l'essai, personne ne
peut se connecter. Chacun se reconnecte ensuite une fois ; un jeton déjà donné marche jusqu'à sa fin.

À ne pas casser :

- **Un mot de passe ne s'écrit jamais dans ce fichier.** Écrire `${NOM}`, et donner cette variable dans
  [`deployment.yaml`](../helm/charts/keycloak/templates/deployment.yaml), lue dans un Secret, sans
  `optional`. Si elle manque, Keycloak démarre quand même, et le texte `${NOM}` devient le mot de passe.
- **L'`id` d'un compte ne change pas.** C'est le `sub` du jeton, qu'Order enregistre avec chaque commande.
- **Un service de plus a besoin de son audience** : l'ajouter sous `protocolMappers`, aux deux applis
  (`goodfood-web` et `goodfood-mobile`), sur le modèle des autres. Sans elle, un service qui vérifie
  l'audience refuse le jeton. Celle de la gateway, `spring-cloud-gateway`, doit rester : sans elle, la
  gateway refuse tous les jetons.
- **Pas de clé `clientScopes`.** Keycloak n'ajouterait plus les siens, et le jeton perdrait `sub` et les
  rôles.
- **L'appli `admin-cli` reste coupée** (`"enabled": false`). Keycloak l'ajoute à chaque realm. Active, elle
  donnerait un jeton contre un mot de passe, sans passer par la page de connexion.

## La clé qui signe les jetons

Keycloak signe chaque jeton avec une clé privée, rangée dans le Secret `keycloak-signing-key`. Les services
vérifient la signature avec la clé publique qui va avec, que Keycloak donne à qui la demande.

**Qui lit ce Secret peut fabriquer un jeton pour n'importe quel compte et n'importe quel rôle**, sans mot de
passe. Ne pas l'afficher, ne pas le copier hors du cluster.

La clé reste la même quand Keycloak redémarre : c'est ce qui garde bons les jetons déjà donnés. Pour la
changer, par exemple si quelqu'un l'a lue :

```bash
cluster_kubectl delete secret keycloak-signing-key
bash infra/minikube/deploy-goodfood.sh
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-keycloak"
cluster_kubectl rollout status "deployment/$GOODFOOD_RELEASE-keycloak"
```

Redémarrer ensuite la gateway et chaque service qui vérifie des jetons. Sinon, ils gardent l'ancienne clé
en mémoire et acceptent encore ce qu'elle a signé (essayé avec Catalog) :

```bash
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-spring-cloud-gateway"
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-catalog-service"
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-order-service"
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-delivery-service"
```

Les mots de passe se changent comme la clé, avec `keycloak-demo-users` ou `keycloak-admin` à la place de
`keycloak-signing-key`. Les services n'ont alors pas à redémarrer.

## Vérifier un jeton dans un service

| À vérifier | Attendu |
|---|---|
| La signature | RS256, avec la clé publique lue sur `http://keycloak:8080/realms/goodfood/protocol/openid-connect/certs` |
| L'émetteur, `iss` | `<adresse publique>/realms/goodfood`. L'adresse publique est `global.publicUrl` : Helm la donne à tous les charts, celui du service peut donc la lire sans la recopier, comme le fait celui de la [gateway](../helm/charts/spring-cloud-gateway/templates/deployment.yaml) |
| L'audience, `aud` | Une liste, qui contient le nom du service, par exemple `order-service` |
| La fin, `exp` | Pas encore passée |

Le rôle est dans `realm_access.roles`, et l'identifiant de la personne dans `sub`.

**Il y a deux adresses, et c'est voulu.** Un service joint Keycloak par l'adresse du cluster,
`http://keycloak:8080`, mais le jeton porte l'adresse publique, celle du navigateur. Comparer `iss` à
l'adresse du cluster refuserait tous les jetons.

- En .NET, on ne donne que l'adresse du cluster, `http://keycloak:8080/realms/goodfood`, comme `Authority` :
  la bibliothèque y lit elle-même l'émetteur et l'adresse de la clé publique. C'est ce que fait
  [Catalog](../../services/catalog-service/README.md).
- Ailleurs, donner les deux : l'émetteur et l'adresse de la clé.

## Limites

- Keycloak tourne en mode développement et sans HTTPS : pour ce POC seulement.
- Essayé le 23/12/2026 dans un cluster Minikube sous Linux, installé par `deploy-goodfood.sh`, arrêt et
  redémarrage du cluster compris. Pas encore sous Windows ni macOS.
- La page « compte » de Keycloak (`/realms/goodfood/account/`) accepte la connexion, puis refuse nos comptes
  (`401`) : elle demande des rôles que l'import du realm ne leur donne pas. GoodFood ne s'en sert pas.
