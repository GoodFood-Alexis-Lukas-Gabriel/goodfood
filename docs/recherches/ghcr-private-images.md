# Faire télécharger à Minikube des images privées de GHCR

Piste, pas une décision (voir le README de ce dossier). Ce qui a été retenu pour GF-65 est dans le [livret](../livret-scrum.md), D-36.

## Question

Le 22/12/2026, pour GF-65 (décision D-11 du [livret](../livret-scrum.md)). Comment un cluster Minikube, sur un poste ou dans la CD, télécharge-t-il nos images privées ? Avec quel jeton, à quelles limites, et peut-on les rendre publiques ? Essayé sur un cluster jetable le 23/12, sans vrai jeton.

## Réponse

**Retenu : un Secret de registre posé sur le compte de service `default` du namespace**, par `infra/minikube/deploy-goodfood.sh`. Aucun chart à modifier.

### Les façons de faire

| Façon | Règle | Laisse |
|---|---|---|
| Secret sur le compte `default` | un seul endroit, tous les pods sans `serviceAccountName`, `Job` de migration compris | à faire avant `helm` ; `kubectl patch` remplace toute la liste |
| `imagePullSecrets` dans chaque chart | visible dans le chart, marche avec tout compte de service | les charts d'Alexis n'ont pas ce champ : à ajouter partout |
| `docker pull` puis `minikube image load` | aucun jeton dans le cluster | un chargement par image et par mise à jour ; `docker login` reste nécessaire |
| Addon `registry-creds` | crée les Secrets et les pose sur `default` | image d'un tiers (`upmcenterprises/registry-creds:1.10`, dépôt sans envoi depuis le 31/07/2023), configuration interactive |
| Paquets publics | plus de jeton | irréversible (voir plus bas) |

- Un pod créé avec le compte `default` reçoit ses `imagePullSecrets` « automatically » ; les pods déjà créés ne changent pas ([doc Kubernetes](https://kubernetes.io/docs/tasks/configure-pod-container/configure-service-account/)). Les `Deployment` et `Job` de Catalog et d'Order ne nomment aucun compte de service : ils héritent, même avec `automountServiceAccountToken: false`. Essayé : les 7 pods, `Job` de migration compris, portent `ghcr-pull`.
- `kubectl create secret docker-registry --docker-password=…` met le jeton dans un argument, que les autres programmes du poste peuvent lire. Le script écrit donc le Secret en JSON et l'envoie à `kubectl create -f -`.
- **Quelle étiquette :** les charts prennent `dev` avec `pullPolicy: IfNotPresent`. Un nœud qui a déjà une image `dev` ne reprendrait pas la nouvelle (`DÉDUIT`). Le script demande donc `sha-<commit>`, que la CD publie aussi (`cd.yml`, `docker/metadata-action`).
- **Un jeton refusé** se voit sur le pod : `ErrImagePull`, puis `ImagePullBackOff`. Essayé avec un faux jeton : « failed to authorize: failed to fetch oauth token: unexpected status from GET request to https://ghcr.io/token…: 403 Forbidden ». Le script ne le redemande pas tout seul : effacer le Secret, puis relancer.

### Quel jeton

- **Sur un poste : un jeton classique avec `read:packages` seul**, un par membre, avec une date de fin. GitHub Packages « only supports authentication using a personal access token (classic) » : un jeton fin ne marche pas ([doc](https://docs.github.com/en/packages/learn-github-packages/about-permissions-for-github-packages), lue le 22/12). Le compte doit aussi avoir le droit de lire le paquet.
- Un paquet lié à un dépôt hérite par défaut de ses droits d'accès, pas de sa visibilité ([doc](https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility)).
- **Dans la CD : le `GITHUB_TOKEN`**, avec `permissions: { contents: read, packages: read }` sur le job `deploy-minikube`. Le dépôt qui publie le paquet depuis son workflow y a accès, sauf si l'organisation a coupé l'héritage (même page).
- Ce jeton expire à la fin du job ([doc](https://docs.github.com/en/actions/concepts/security/github_token)) : bon pour le cluster jetable, jamais sur un poste.

### Limites de l'offre Free

- Registre de conteneurs : « storage and bandwidth […] is currently free », avec un préavis d'au moins un mois avant tout changement ([doc de facturation](https://docs.github.com/en/billing/concepts/product-billing/github-packages), lue le 22/12).
- Le barème des autres paquets privés pour une organisation Free est de 500 Mo de stockage (partagés avec les artefacts d'Actions) et 1 Go de transfert par mois ; il ne s'applique pas aux images tant que la phrase ci-dessus vaut.
- Un téléchargement depuis Actions avec le `GITHUB_TOKEN` n'est pas décompté.

### Rendre les images publiques

- La visibilité d'un paquet se règle à part de celle du dépôt ([doc](https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility)) : possible avec un dépôt privé, si l'organisation autorise la création de paquets publics.
- **Irréversible** : « Once you make a package public, you cannot make it private again. » (même page).
- N'importe qui télécharge alors sans compte. Il verrait le contenu de l'image : les assemblages .NET, qui se décompilent, et pour les services Django le code source lui-même (`DÉDUIT`). Non recommandé.

## Sources

Liens ci-dessus. Sources des pages GitHub relues dans [`github/docs`](https://github.com/github/docs), branche `main`, le 22/12. Addon : [minikube, *Registries*](https://minikube.sigs.k8s.io/docs/handbook/registry/), [`addons.go` en v1.39.0](https://github.com/kubernetes/minikube/blob/v1.39.0/pkg/minikube/assets/addons.go), [dépôt de l'outil](https://github.com/upmc-enterprises/registry-creds). Chargement d'image : [*Pushing images*](https://minikube.sigs.k8s.io/docs/handbook/pushing/). Dépôt : `.github/workflows/cd.yml`, charts des branches d'Alexis.

## Limites

- **Aucun téléchargement réussi n'a été vu** : aucun vrai jeton n'a été créé. À vérifier au premier run de la CD qui installe un service, puis sur un poste.
- Réglages de l'organisation non lus : restriction des jetons classiques, création de paquets publics, héritage des droits. Pour les jetons classiques, la doc dit qu'ils sont acceptés par défaut (« By default, both […] are enabled », [doc](https://docs.github.com/en/organizations/managing-programmatic-access-to-your-organization/setting-a-personal-access-token-policy-for-your-organization), lue le 23/12) ; le nôtre n'a pas été changé pendant le guide des réglages du 20/12 (`DÉDUIT` : accepté). Un propriétaire le voit dans les réglages de l'organisation, *Personal access tokens → Settings*, onglet *Tokens (classic)*. S'ils étaient refusés, GitHub répondrait lui aussi 403 ([doc](https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/managing-your-personal-access-tokens), lue le 23/12).
- Existence des paquets sur GHCR non vérifiée. Aucun service n'ayant de `Dockerfile` sur `dev`, il ne devrait pas y en avoir (`DÉDUIT`).
- Droit de lecture des paquets pour Alexis et Lukas : à voir au premier paquet publié.

## Pourra resservir pour

GF-65 (déploiement), GF-67 (Secrets), job `deploy-minikube` de `cd.yml`, recette sur les postes (D-11).
