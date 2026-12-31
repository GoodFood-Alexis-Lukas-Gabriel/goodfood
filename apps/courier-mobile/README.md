# courier-mobile

L'appli Android du livreur : connexion, courses proposées, trajet, position GPS, récupération et remise du repas.
Stack : **Capacitor 8 et React**, avec les outils du [site client](../customer-web/README.md) (Vite, TypeScript, Vitest) et
la même connexion par Keycloak (décision D-60 du [livret Scrum](../../docs/livret-scrum.md)).

Point de départ visuel : les [maquettes du bloc 1](../../docs/mockups/README.md), avec leurs écarts avec le POC.

> **État** : tout le parcours, de la connexion à la remise du repas (GF-59). `npm test` joue ce parcours et contrôle
> l'accessibilité des écrans, à chaque PR. L'appli Android elle-même est construite par la CD, après la fusion dans `dev`, et
> [essayée sur un téléphone simulé](../../tests/end-to-end/README.md#le-parcours-dans-lappli-du-livreur) avant une démonstration.

## Organisation

```text
courier-mobile/
├── package.json             dépendances et commandes (détecté par la CI)
├── .nvmrc                   version de Node, lue par la CI
├── capacitor.config.json    réglages de Capacitor : requêtes, journal
├── index.html               page unique, où React s'affiche
├── android/                 le projet Android
├── scripts/                 le téléphone simulé qui suit le trajet de Lille
├── tests/                   le parcours joué dans l'appli, sur un téléphone simulé
└── src/
    ├── main.tsx             démarrage : routeur, connexion, courses
    ├── App.tsx              les écrans et leurs adresses
    ├── config.ts            adresse de GoodFood
    ├── auth/                connexion Keycloak, jeton et son renouvellement
    ├── api/                 appels à la gateway
    ├── missions/            les courses : liste, étapes, boutons
    ├── position/            écoute du GPS et envoi à Delivery
    ├── map/                 la carte du trajet
    ├── pages/               connexion, et compte qui n'est pas livreur
    └── components/          icônes, messages, menu de profil, chargement
```

Les tests de Vitest sont à côté du code qu'ils vérifient, et `src/test/` leur donne un faux GoodFood. `tests/` ne contient que
le parcours sur un téléphone simulé : il cherche les textes des écrans, en changer un demande de le changer là aussi.

`android/` a été créé par Capacitor (`npx cap add android`), puis changé à la main : autorisations de position, retour de
connexion, HTTP permis pour `localhost` seulement, écran gardé allumé, icône. Capacitor y recopie l'appli construite à
chaque lancement : ces copies ne sont pas dans Git.

## Le parcours

| Étape | Écran | Appel à [Delivery](../../services/delivery-service/README.md) |
|---|---|---|
| Se connecter | `LoginPage`, puis Keycloak dans le navigateur du téléphone | |
| Voir les courses proposées et les siennes | `MissionsPage`, relue toutes les 5 secondes | `available`, `mine` |
| Accepter | `MissionOffer` | `accept` |
| Aller au restaurant, récupérer le repas | `MissionInProgress` | `route`, `positions`, `pickup` |
| Aller chez le client, remettre le repas | `MissionInProgress` | `positions`, `complete` |
| Course finie | `MissionDelivered` | |

Un compte qui n'est pas livreur arrive sur `NotCourierPage`.

## Sans réseau

- **Récupérer et remettre** : l'appui est gardé dans le téléphone (`src/missions/pendingConfirmations.ts`), et l'écran
  avance. L'étape part tout de suite, puis de nouveau 5 secondes après chaque échec. Fermer l'appli ou devoir se
  reconnecter ne la perd pas.
- **Une étape à la fois**, dans l'ordre des appuis, toutes courses confondues. Limite : si Delivery échouait toujours sur la
  même course, les étapes suivantes attendraient, et la déconnexion aussi.
- **Envoyée deux fois** : sans effet, Delivery reconnaît une étape déjà faite.
- **Refusée** : l'étape est retirée, et l'appli le dit au livreur. Une panne n'est pas un refus : l'appli réessaie.
- **Accepter** n'est jamais gardé : un autre livreur a pu prendre la course. L'appli demande de réessayer.
- **Se déconnecter** est refusé tant qu'une étape attend, et sans réseau.
- **Ce que le téléphone garde** : le livreur, la course et l'étape, jusqu'à la réponse de Delivery. Un autre livreur qui se
  connecte n'envoie pas les étapes du premier.

## La position

- **Quand** : dès qu'une course est acceptée, jusqu'à ce que Delivery ait enregistré la remise, toutes les 5 secondes.
  L'heure envoyée est celle du relevé GPS : le badge « En direct » du client dit donc la vérité (décision D-49).
- **Un envoi à la fois** : si le réseau traîne, l'appli saute à la position la plus récente.
- **GPS refusé, coupé ou approximatif** : un message dit quoi faire, et la livraison reste possible.
- **Limites** (DL-66) : l'appli doit rester à l'écran, qu'elle garde allumé. Hors du centre de Lille, le client ne voit pas
  le livreur sur sa carte ; l'appli le dit au livreur.

## Le jeton

Il reste en mémoire, comme sur le site : fermer l'appli le perd, et un appui suffit pour se reconnecter tant que la session
Keycloak dure. Il est renouvelé quand la gateway le refuse, et pas d'avance : sans réseau, un renouvellement raté
déconnecterait le livreur en pleine course. Seul un refus de Keycloak ramène à la connexion.

Ce que l'appli doit respecter avec Capacitor, et pourquoi : [recherche](../../docs/recherches/mobile-app-stack.md#ce-que-lappli-doit-respecter).

## Ce qui vient du site

Trois fichiers seulement vont chercher quelque chose dans `apps/customer-web/`, sans le copier : `src/api/contract.ts` (types
de l'API), `src/map/lilleMap.ts` (carte de Lille) et `src/components/pictures.ts` (logo et fruits). Déplacer ces fichiers dans
le site, ou leur ajouter une bibliothèque, casse la construction de l'appli.

## Commandes

Il faut [Node.js](https://nodejs.org/) dans la version de [`.nvmrc`](.nvmrc). Depuis ce dossier :

```bash
npm ci              # installer les dépendances, une fois
npm run lint        # oxlint
npm test            # Vitest, sans téléphone ni serveur, et la couverture dans coverage/ (lue par Sonar)
npm run build       # vérification TypeScript, puis l'appli web dans dist/
```

### Lancer l'appli

Il faut en plus :

- le JDK 21 et le SDK Android 36, par
  [Android Studio](https://capacitorjs.com/docs/v8/getting-started/environment-setup) ou
  [sans lui](../../docs/recherches/mobile-app-stack.md#outils-android-sans-android-studio) ;
- un téléphone simulé avec Chrome, ou un vrai, branché en USB avec le débogage activé : Android 8 ou plus, et un
  « Android System WebView » à jour (114 ou plus) ;
- GoodFood [ouvert sur ce PC](../../infra/minikube/README.md#ouvrir-goodfood).

```bash
npm run android     # construit l'appli, l'installe et la lance
```

Le téléphone joint le GoodFood du PC, `http://localhost:8080`, par le câble : la commande s'en occupe. Après un
débranchement, la relancer, ou taper `adb reverse tcp:8080 tcp:8080`.

Se connecter avec le [compte de démonstration](../../infra/keycloak/README.md#les-comptes-de-démonstration) `demo-livreur`.

### Faire avancer le livreur

Un vrai téléphone donne sa vraie position. Un téléphone simulé peut suivre le trajet de Lille, celui que Delivery affiche :

```bash
python3 scripts/move_phone.py --seconds 120
```

### Installer l'appli sans la construire

La CD garde 90 jours l'appli construite à chaque fusion dans `dev`. Il suffit alors de `adb`, qui vient avec les
[Platform-Tools](https://developer.android.com/tools/releases/platform-tools) d'Android, et de `gh`, connecté à GitHub :

```bash
last_cd_run="$(gh run list --workflow cd.yml --branch dev --status success --limit 1 --json databaseId --jq '.[0].databaseId')"
gh run download "$last_cd_run" --name courier-app
adb install -r app-debug.apk
adb reverse tcp:8080 tcp:8080
```

`INSTALL_FAILED_UPDATE_INCOMPATIBLE` : le téléphone a déjà une appli construite ailleurs, donc signée avec une autre clé.
La retirer avec `adb uninstall fr.goodfood.courier`, puis recommencer.

## Préparer la démonstration

**Prendre le téléphone simulé.** Il suit le trajet de Lille, donc le client voit le livreur avancer. Un vrai téléphone
donne la position de la salle : hors du centre de Lille, la carte du client reste sans livreur.

Une fois, sur le PC de la démonstration :

1. Créer le téléphone simulé avec Android Studio (*Device Manager*) : un Pixel 7, avec une image « Google APIs » d'Android
   16 (API 36), qui a déjà Chrome. Il prend 4,2 Gio de mémoire, en plus du cluster.
2. Installer l'appli.
3. Jouer l'[essai complet](../../tests/end-to-end/README.md#le-parcours-dans-lappli-du-livreur) :
   `bash tests/end-to-end/run-courier-app.sh`, depuis la racine. Il répond aussi aux questions que Chrome pose à sa première
   ouverture. À refaire après chaque changement de l'appli.

Le jour même, dans l'ordre :

1. Démarrer le cluster et [ouvrir GoodFood](../../infra/minikube/README.md#ouvrir-goodfood).
2. Démarrer le téléphone simulé, puis `adb reverse tcp:8080 tcp:8080`.
3. Se connecter dans l'appli avec `demo-livreur`, et sur le site avec `demo-client`.
4. Passer une commande sur le site, l'accepter dans l'appli, puis lancer `python3 scripts/move_phone.py`.

Si quelque chose lâche :

| Panne | Secours |
|---|---|
| L'appli ne joint plus GoodFood | Relancer `adb reverse tcp:8080 tcp:8080`, puis vérifier que le tunnel du cluster tourne |
| Le téléphone simulé ne démarre pas | Un vrai téléphone, préparé la veille avec l'appli et le débogage USB. Tout le parcours marche, sans livreur sur la carte du client |
| Aucun téléphone | `bash tests/end-to-end/run.sh`, depuis la racine : il passe une commande et joue le livreur par l'API, jusqu'à la remise du repas |
