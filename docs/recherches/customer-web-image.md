# Image du site client : quoi servir, avec quoi, sous quelle adresse

Piste, pas une décision (voir le [README](README.md) de ce dossier). Ce qui a été retenu est dans le
[livret](../livret-scrum.md), D-57, et dans [`apps/customer-web/`](../../apps/customer-web/README.md).

## Question

30/12/2026, GF-57. Quelle image sert les fichiers construits du site ? Comment lui donner le contrat qu'elle lit dans
`apis/`, hors de son dossier ? Où mettre les adresses, qui changent d'un environnement à l'autre ? Que doit-elle interdire
au navigateur ?

## Réponse

« Essayé » : lancé le 30/12/2026 sur un poste sous Linux, hors de Minikube.

### L'image de base : `nginx:1.30-alpine-slim`

Failles HIGH et CRITICAL qui ont un correctif, donc celles qui arrêtent la CD : Trivy 0.70.0, sa version, avec les failles
connues le 30/12/2026. Tailles à télécharger, en `amd64`.

| Image | Version | Taille | Construite le | Failles | `apk upgrade` suffit ? |
|---|---|---|---|---|---|
| **`nginx:1.30-alpine-slim`** | 1.30.9 | 8,2 Mo | 09/12/2026 | 9, toutes dans BusyBox | **Oui : 0 dans notre image (essayé)** |
| `nginx/nginx-unprivileged:1.30-alpine-slim` | 1.30.9 | 8,2 Mo | 28/12/2026 | 9, les mêmes | Oui (`DÉDUIT` : mêmes paquets) |
| `nginxinc/nginx-unprivileged:stable-alpine-slim` | 1.30.6 | 8,2 Mo | 19/10/2026 | 22, dont 4 critiques dans nginx | Pas essayé |
| `caddy:2-alpine` | 2.11.9 | 24,8 Mo | 05/11/2026 | 21, dont 8 dans le programme Caddy | Non : `apk` ne change pas ce programme |
| `joseluisq/static-web-server:2-alpine` | 2.44.4 | 8,0 Mo | 15/12/2026 | 13, dans BusyBox et OpenSSL | Oui (`DÉDUIT`) |

- **Piège** : `nginxinc/nginx-unprivileged`, le nom que donnent beaucoup de tutoriels, est resté à 1.30.6. Le projet
  publie maintenant sous `nginx/nginx-unprivileged` (son README). nginx a corrigé des failles dans 1.30.7, 1.30.8 et 1.30.9
  (ses avis de sécurité).
- **L'image officielle plutôt que la version « unprivileged »** : la seconde n'ajoute que quatre réglages (port 8080, pas
  de `user`, fichier `pid` et dossiers temporaires dans `/tmp`), que notre `nginx.conf` porte déjà.
- **1.30 est la branche stable, 1.31 celle du développement** (nginx.org). D'où la règle de Dependabot, qui n'en propose pas
  l'autre ([décision](../consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)).
- **Les correctifs** viennent de deux endroits : ceux d'Alpine par `apk upgrade`, ceux de nginx par l'image de base, dont la
  version est figée. La CD refait l'étape `runtime` à chaque passage, et prend donc les deux.

L'image obtenue pèse 9,6 Mo. Lancée comme dans le chart (lecture seule, `/tmp` seul en écriture, compte 10001, aucune
capacité Linux, 64 Mio), elle répond (essayé) :

| Demande | Réponse |
|---|---|
| `/`, `/panier`, `/commandes/1`, `/connexion/retour?code=…` | 200, la page du site, `Cache-Control: no-cache` |
| `/` avec l'`ETag` déjà reçu | 304 |
| `/assets/index-….js` | 200, gardé un an (`immutable`), compressé si le navigateur l'accepte |
| `/assets/absent.js` | 404, et non la page du site, que le navigateur lirait comme du JavaScript |
| `/healthz` | 200 |
| `POST /` | 405 |

- **Rien dans le journal**, même pour le retour de connexion : l'adresse y porte le code que Keycloak vient de donner.
- **Mémoire** : 5 à 9 Mio au repos, 12 au plus fort de 2 000 requêtes, 60 à la fois (deux mesures).
- **Arrêt** : 0,2 s, code 0. L'image officielle demande à nginx de finir ses réponses (`StopSignal SIGQUIT`), et le garde
  même quand on remplace son point d'entrée.

### Le contrat : un contexte de build nommé

Le site lit un seul fichier hors de son dossier, `apis/events/address.v1.schema.json`. Docker ne donne à un build que le
dossier qu'on lui passe, sauf si on en nomme un autre : `--build-context apis=apis`, puis `COPY --from=apis …`.

- `docker/build-push-action` a la même option, `build-contexts`.
- L'option peut être donnée à tous les modules : un `Dockerfile` qui ne s'en sert pas se construit sans avertissement
  (essayé). Aucun cas à part, donc, ni dans `cd.yml`, ni dans `deploy-goodfood.sh`.
- BuildKit n'envoie que le fichier copié, pas tout `apis/` : 195 octets sur 208 Ko (essayé).
- **Oubliée**, elle donne un message trompeur : Docker cherche une image qui s'appellerait `apis` sur Docker Hub (« failed
  to resolve source metadata for docker.io/library/apis:latest », essayé). D'où la commande écrite en tête du `Dockerfile`.
- **Liste blanche dans `.dockerignore`** : Vite lit un `.env.local` au moment de construire. Sans elle, une image faite sur
  un poste emporterait l'adresse de développement (essayé).

Écartés : partir de la racine du dépôt (un champ de plus dans `detect-modules.sh`, et un module à part dans trois fichiers) ;
copier le contrat dans le site (il faudrait le garder à jour).

### Les adresses : aucune dans l'image

Vite écrit les variables `VITE_*` dans le code livré : une adresse donnée à la construction demanderait une image par
environnement. Servi par la gateway, le site a la même adresse que l'API et que Keycloak : il prend `window.location.origin`,
celle de la page ouverte. Aucune de nos adresses (`localhost:8080`, `8090` ou `5173`) dans le code de l'image (essayé).

Écarté : un `config.js` lu au démarrage, qui ne sert que si le site et la gateway ont deux adresses.

### Ce que la page a le droit de charger (CSP)

Le site et les pages de connexion de Keycloak ont la même adresse. Pour un navigateur, c'est donc le même site : un script
glissé dans le nôtre pourrait lire ces pages (`DÉDUIT`). L'en-tête `Content-Security-Policy` n'autorise que les fichiers du
site et les appels à sa propre adresse :

```text
default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self';
base-uri 'none'; form-action 'none'; frame-ancestors 'none'
```

Essayé dans Chromium 156 sans écran, sur l'image : `/connexion`, `/panier` et une adresse inconnue affichent la page de
connexion, sans aucune ligne dans la console. Contre-épreuve : avec `style-src 'none'`, la console signale le style refusé.
Un `'self'` ne nomme aucune adresse : la même ligne vaut partout.

## Sources

Lues le 30/12/2026.

- nginx : https://nginx.org/en/download.html (branches) et https://nginx.org/en/security_advisories.html ; README de
  https://github.com/nginx/docker-nginx-unprivileged (changement de nom sur Docker Hub).
- Docker : README et `action.yml` de `docker/build-push-action`, version 7.4.0 (`build-contexts`) ;
  https://docs.docker.com/reference/cli/docker/buildx/build/#build-context.
- Node 22 : suivi jusqu'au 30/04/2027 (`schedule.json` de https://github.com/nodejs/Release).
- Essais : Docker 29.9.3 avec BuildKit, Trivy 0.70.0, Chromium 156, sur le site construit avec Vite 8.

## Limites

- **Essayé le 30/12/2026 dans Minikube**, avec tout GoodFood, dans Chromium et avec le moteur de Safari (WebKit de Playwright,
  sous Linux) : connexion, commande jusqu'à « Livrée », rien dans la console, donc la CSP tient. Les en-têtes de cache et la
  compression traversent la gateway.
- **Pas essayé** : un vrai Safari, sur un Mac ; Docker Desktop. `build-contexts` sur GitHub se voit à la première CD.
- `deploy-goodfood.sh` prévient quand la branche modifie un service, en ne regardant que son dossier : un changement du seul
  contrat d'adresse n'est pas signalé pour le site.
- Les failles et les versions changent chaque jour : le tableau vaut pour le 30/12/2026.

## Pourra resservir pour

GF-57 (parcours dans un vrai navigateur), un autre module qui lit un contrat à la construction, et toute image qui sert des
fichiers.
