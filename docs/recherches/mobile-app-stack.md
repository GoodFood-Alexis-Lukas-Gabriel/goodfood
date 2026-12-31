# Avec quoi faire l'appli mobile du livreur

## Question

30/12/2026, GF-58. L'architecture recommandait React Native avec Expo. Le site client est écrit en React depuis (D-56).
Faut-il garder Expo, ou installer sur le téléphone une appli faite avec les outils du site ? Et cette appli peut-elle se
connecter à Keycloak et appeler l'API sans rien ouvrir de plus dans la gateway ?

## Réponse

**Retenu** : Capacitor (décision D-60 du [livret Scrum](../livret-scrum.md)). C'est une appli Android installée, avec son
icône et le GPS du téléphone, dont les écrans sont des pages React affichées par Android. Essai de connexion réussi.

### Les deux façons de faire

| | Expo (SDK 58, React Native 0.88) | Capacitor 8.7 |
|---|---|---|
| Écrans | Composants de React Native : ni HTML, ni CSS, donc rien du site ne s'affiche tel quel | HTML, CSS et React, comme le site |
| Connexion Keycloak | `expo-auth-session`, à apprendre. La documentation d'Expo n'a pas d'exemple avec Keycloak | `oidc-client-ts`, déjà dans le site, avec la page de connexion ouverte dans le navigateur du téléphone |
| Carte du trajet | À redessiner avec `react-native-svg` ; Google Maps demande une clé | Le dessin des rues de Lille du site (D-58) |
| Tests | Jest (`jest-expo`) et React Native Testing Library. Aucune documentation lue ne parle de Vitest pour React Native | Vitest, Testing Library et axe, comme le site |
| Construire l'appli Android | SDK Android 37, NDK (664 Mo à télécharger), JDK 17 | SDK Android 36, sans NDK, JDK 21 |
| Node | 22.13 ou plus | 22 ou plus. **Capacitor 9 demande Node 24** : rester en 8 tant que le projet est en Node 22 |

Pareil des deux côtés : un téléphone branché ou simulé, l'HTTP non chiffré refusé par défaut par Android, et pas d'iPhone.
Pour un iPhone, il faut un Mac, ou un compte Apple payant avec le service en ligne d'Expo.

### L'essai de connexion

Une appli presque vide, en version finale (3,9 Mo), sur un téléphone Android 16 simulé. En face : Keycloak 26.8.4 avec le
realm du projet, la gateway et Delivery, sans le cluster. 13 contrôles sur 13, en 61 s :

- la connexion de `demo-livreur` ouvre la page de Keycloak dans Chrome, puis revient dans l'appli par `goodfood://callback` ;
- la liste des missions répond `200` à travers la gateway ;
- le jeton se renouvelle ; appli fermée puis relancée, un appui suffit pour se reconnecter, sans mot de passe ;
- après une déconnexion, Keycloak redemande le mot de passe ;
- le journal du téléphone ne contient ni jeton, ni code de connexion.

Le téléphone joint `http://localhost:8080`, la seule adresse publique de GoodFood (D-41), par le câble USB :
`adb reverse tcp:8080 tcp:8080`. À relancer après chaque débranchement. `10.0.2.2`, l'autre adresse du PC vue d'un téléphone
simulé, ne correspond pas à celle que Keycloak écrit dans les jetons.

### Ce que l'appli doit respecter

1. **Envoyer les requêtes par Android, pas par la page** (`CapacitorHttp.enabled: true`). Envoyées par la page, elles viennent
   de `https://localhost`, que la gateway refuse (`403`, essayé). Par Android, la gateway n'a rien à changer.
2. **Mettre soi-même une limite de temps à chaque appel.** Avec ce réglage, un `fetch` qui n'est pas une lecture part sans
   aucun délai, et ne transmet pas l'ordre d'arrêt : sans réponse, il peut attendre sans fin (lu dans le code).
3. **Ne pas appeler `Browser.close()` au retour de connexion.** L'adresse `goodfood://` ferme déjà l'onglet ; l'appeler
   ensuite laisse une page vide par-dessus l'appli.
4. **Se déconnecter en révoquant le jeton** (`revokeTokens(['refresh_token'])`, puis `removeUser()`), pas comme le site. La
   déconnexion du site ouvre une adresse qui contient le jeton d'identité, et Android recopie cette adresse dans son
   journal. `revokeTokenAdditionalContentTypes: ['text/plain']` est nécessaire, sinon la réponse vide de Keycloak passe pour
   une erreur.
5. **Couper le journal de Capacitor** (`loggingBehavior: "none"`) : en version de développement, il écrit le contenu de chaque
   appel, donc le jeton (lu dans le code).
6. **Permettre l'HTTP non chiffré pour `localhost` seulement**, par un fichier `network_security_config.xml`.

### Le GPS

Lu dans le code du plugin `@capacitor/geolocation` 8.2.7, puis essayé dans l'appli sur le téléphone simulé (GF-59) :

- une position est demandée à intervalle fixe (`interval`), sans distance minimale. Essayé avec 5 s : téléphone immobile ou en
  mouvement, une position toutes les 5,0 s, reçue par Delivery 1 s après son relevé ;
- si la **première** position n'arrive pas avant `timeout`, l'écoute s'arrête ;
- **ensuite**, si la localisation est coupée, le plugin ne dit rien : ni position, ni erreur. L'appli doit donc surveiller le
  silence elle-même. Essayé, avec une écoute relancée après 20 s de silence : l'appli prévient le livreur en 18 s, et l'envoi
  reprend seul 22 s après la remise en route ;
- une position approximative compte comme une autorisation accordée ;
- appli cachée ou écran éteint, plus de position : le plugin ne gère pas l'arrière-plan. Essayé : aucune position en 25 s, et
  l'envoi reprend dès que l'appli revient à l'écran.

Quand on coupe la localisation du téléphone, Google ouvre sa propre fenêtre par-dessus l'appli. Elle ne vient pas du plugin,
et ne revient pas une fois fermée.

Le parcours entier a aussi été joué avec GoodFood dans Minikube : une commande passée sur le site, acceptée, récupérée et
livrée dans l'appli. La cliente a vu le livreur avancer, « En direct » du début à la fin.

Sur un téléphone simulé, `adb emu geo fix <longitude> <latitude>` donne la position, longitude d'abord. La commande n'existe
pas pour un vrai téléphone.

### Outils Android, sans Android Studio

Command-line tools, `platform-tools`, plateforme 36, `build-tools` 35 et 36, une image système et l'émulateur 37.3.10, installés dans
un dossier à part. Mesuré sur un PC Linux :

| Quoi | Mesure |
|---|---|
| Disque, tout compris | 9,7 Go |
| Mémoire du téléphone simulé | 4,2 Gio |
| Première construction de l'appli, puis les suivantes | 53 s, puis 9 à 24 s |
| Démarrage du téléphone simulé | 10 à 16 s |

- Prendre une image `google_apis` : elle a Chrome (133 dans l'image de l'API 36), qu'il faut pour la page de connexion.
- Affichage : `-gpu auto`. `swiftshader` a fait planter l'émulateur, et `host` abîme les textes.
- Les machines de GitHub ont déjà le SDK Android et peuvent lancer un émulateur, après une règle `udev` qui ouvre `/dev/kvm`.
  Le parcours complet y prend 10 à 13 minutes, GoodFood compris.

**Le téléphone simulé sur GitHub, à côté de GoodFood** (essais du 31/12/2026) :

- **L'allumer en premier.** Il se dit démarré en 32 à 49 s, mais ses services bloquent encore pendant des minutes : fenêtres « isn't
  responding », appuis sans effet, une fois un plantage du système. Le même parcours passe 3 fois sur 8 quand il démarre après
  GoodFood, et 10 fois sur 10 quand il démarre avant.
- **Fixer `ANDROID_AVD_HOME`** : sans lui, `avdmanager` range le téléphone dans un dossier où l'émulateur ne le cherche pas.
- **`hide_error_dialogs` à 1** (réglage global d'Android) : plus de fenêtre d'erreur par-dessus l'appli. Android ferme alors
  lui-même le programme bloqué.
- **Taper dans Chrome** : attendre que le champ ait le curseur, puis une lettre à la fois. D'un coup, « demo-livreur » est arrivé
  « mdemo » ou « edem ».

## Sources

Lues le 30/12/2026.

- Capacitor, documentation : [installation](https://capacitorjs.com/docs/v8/getting-started/environment-setup) (Node 22),
  [Android](https://capacitorjs.com/docs/v8/android) (Android 7 ou plus), [requêtes](https://capacitorjs.com/docs/v8/apis/http)
  (« patching `fetch` and `XMLHttpRequest` to use native libraries »), [position](https://capacitorjs.com/docs/v8/apis/geolocation)
  (« does not support background geolocation directly »), [versions suivies](https://capacitorjs.com/docs/main/reference/support-policy).
- Capacitor, code des paquets npm : `@capacitor/android` 8.7.2 (`native-bridge.js`, `HttpRequestHandler.java`),
  `@capacitor/geolocation` 8.2.7 et [`ion-android-geolocation`](https://github.com/ionic-team/ion-android-geolocation) 3.0.0.
- Expo : [versions du SDK 58](https://docs.expo.dev/versions/v58.0.0/),
  [connexion](https://docs.expo.dev/versions/v58.0.0/sdk/auth-session),
  [cartes](https://docs.expo.dev/versions/v58.0.0/sdk/map-view), [tests](https://docs.expo.dev/develop/unit-testing),
  [diffusion sur iPhone](https://docs.expo.dev/build/internal-distribution/) ; React Native :
  [versions des outils Android de la 0.88](https://raw.githubusercontent.com/facebook/react-native/0.88-stable/packages/react-native/gradle/libs.versions.toml).
- Android : [HTTP non chiffré](https://developer.android.com/privacy-and-security/security-config),
  [console de l'émulateur](https://developer.android.com/studio/run/emulator-console),
  [réseau de l'émulateur](https://developer.android.com/studio/run/emulator-networking-address).
- GitHub : [outils de la machine `ubuntu-latest`](https://github.com/actions/runner-images/blob/main/images/ubuntu/Ubuntu2604-Readme.md),
  [émulateur dans GitHub Actions](https://github.com/ReactiveCircus/android-emulator-runner). Android :
  [`hide_error_dialogs`](https://android.googlesource.com/platform/frameworks/base/+/refs/heads/android16-release/core/java/android/provider/Settings.java),
  dans le code d'Android 16.
- Essais du 31/12/2026 sur GitHub : dix parcours sur dix verts
  ([run 53036251423](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/53036251423)) ; téléphone démarré en
  dernier, trois sur huit ([run 53034595509](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/53034595509)).
- Essais du 30/12/2026 sur un poste : `@capacitor/app` 8.1.3, `@capacitor/browser` 8.0.6, `@capacitor/geolocation` 8.2.7,
  `oidc-client-ts` 3.5.0, JDK 21.

## Limites

- Rien n'a été essayé avec Expo : cette colonne vient de sa documentation.
- Pas essayé avec Capacitor : un vrai téléphone, donc un vrai GPS, qui peut perdre le signal.
- **Appli arrêtée par Android pendant que la page de connexion est ouverte** : 7 reprises réussies, 3 ratées (« No matching
  state found in storage »), cause inconnue. Un second appui sur « Se connecter » suffit.
- `adb reverse --remove` ne coupe pas une connexion déjà ouverte. Pour simuler une perte de réseau : `adb kill-server`.
- Capacitor 8 ne reçoit plus que des corrections de bugs graves et de sécurité, jusqu'au 30 mai 2027 : la version 9 est
  sortie le 30 novembre 2026. Au-delà du POC, il faudra passer à Node 24, puis à Capacitor 9.
- Keycloak prévient que le réglage « Full scope allowed » du client `goodfood-mobile` disparaîtra un jour.

## Pourra resservir pour

GF-59 (l'appli), GF-60 (essais, construction par GitHub, téléphone de secours), et une appli mobile pour les clients.
