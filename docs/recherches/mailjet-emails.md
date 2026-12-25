# Envoyer l'e-mail avec Mailjet

## Question

22/12/2026, GF-62 : quel client Java, quelles limites de l'offre gratuite, quels
échecs rejouer, quel template, et d'où vient l'adresse du client ?

## Réponse

**Retenu** le 23/12/2026 (D-47 et D-48 du [livret](../livret-scrum.md)) : le SDK
officiel, un template Thymeleaf dans Git, une seule adresse de démonstration, et
une campagne par message contre les doublons. Le code est dans
`services/notification-service`.

### SDK officiel ou appel direct

`com.mailjet:mailjet-client` **6.2.0** (Maven Central, mis à jour le
27/10/2026). Dépôt `mailjet/mailjet-apiv3-java` non archivé, dernier commit le
28/10/2026, 13 tickets ouverts.

Il tire, avec Boot 4.2.1 : `okhttp` **5.0.0-alpha.14** (une version alpha),
`okio-jvm` 3.9.0, `kotlin-stdlib` 2.4.21, `org.json` 20231013, `gson` 2.14.0.
Il compile et envoie avec Boot 4.2.1 (essai contre un faux serveur).

- `org.json` 20231013 a une faille publiée le 09/11/2026
  (GHSA-ghc9-756g-vrcv, déni de service, gravité modérée, corrigée en
  20260719). La chaîne ne bloque que CRITICAL et HIGH.
- **Forcer une version corrigée marche** (essayé avec 20260719 et 20260814 : le
  SDK rend les mêmes réponses pour les neuf cas du tableau des erreurs). La
  déclarer dans notre `dependencyManagement`, car Boot ne la gère pas. Prendre
  **20260814** : 20261213 est sortie le 13/12, et le projet laisse passer
  14 jours avant de prendre une version
  ([consignes](../consignes-et-decisions.md), « Délai de Dependabot »).
- Exclure aussi `com.vaadin.external.google:android-json` de
  `spring-boot-starter-test` : il apporte une seconde copie de
  `org.json.JSONObject`, et Boot affiche « Found multiple occurrences of
  org.json.JSONObject on the class path » (l'avertissement disparaît, essayé).
- Le README du SDK cite `MailjetSocketTimeoutException`, qui n'existe pas dans
  les sources 6.2.0 : un délai dépassé donne
  `MailjetClientCommunicationException`.

La forme connue est **confirmée** en 6.2.0 (`TransactionalEmail`,
`SendContact`, `SendEmailsRequest.sendWith` qui lève `MailjetException`,
`SentMessageStatus.ERROR`). Le code : `MailjetEmailSender`.

Par défaut, OkHttp limite à 10 s la connexion, la lecture et l'écriture, pas
l'appel entier : il faut `callTimeout`. Et si la réponse se perd sur une
connexion déjà ouverte, il renvoie l'e-mail de lui-même, sauf avec
`retryOnConnectionFailure(false)` (essayé le 23/12 : `MailjetEmailSenderTest`).
Un cas échappe à ce réglage : après une réponse 503 avec `Retry-After: 0`, OkHttp
renvoie l'e-mail une fois (code d'OkHttp, et essayé le 23/12 avec un faux
serveur). Il porte la même campagne : Mailjet doit bloquer le doublon.

En échange, un essai peut échouer pour rien : OkHttp reprend sans la vérifier une
connexion inactive depuis moins de 10 s, même si l'autre côté l'a fermée sans
prévenir (code d'OkHttp, et vu avec un faux serveur). Aucun e-mail n'est perdu :
le nouvel essai part 5 s plus tard.

| | SDK | `RestClient` sur `POST /v3.1/send` |
|---|---|---|
| Dépendances ajoutées | 5 bibliothèques, dont une alpha | aucune |
| Code à écrire | peu | quelques records (requête, réponse) |
| Erreurs | exceptions typées, prêtes | codes HTTP à classer |
| Tests | adresse de base remplaçable | `MockRestServiceServer` de Spring |

Authentification de l'appel direct : HTTP Basic, clé publique et clé privée.
La note recommandait `RestClient`, pour un seul appel. **Retenu : le SDK**, le
client officiel (D-48).

### Bac à sable et champs utiles

- `SandboxMode: true` (à la racine du message JSON, `.sandboxMode(true)` dans le
  SDK) : Mailjet valide le contenu et ne livre rien ; la réponse n'a pas de
  `MessageID`. Il faut quand même des clés et le réseau. Il **ne garantit pas**
  l'envoi réel : un expéditeur non validé peut y passer.
- `TextPart` à côté de `HTMLPart` : au moins un des deux ; Mailjet ne fabrique
  pas le texte à partir du HTML.
- `CustomID` (notre `eventId`) et `EventPayload` : étiquettes renvoyées par les
  événements de suivi. `CustomID` : 64 caractères au plus (v3 et v3.1).
- **Pas de clé d'idempotence, mais une protection par campagne** (lu le
  23/12/2026, pas essayé). `DeduplicateCampaign: true` empêche un contact de
  recevoir deux e-mails de la même campagne. Avec `CustomCampaign` = notre
  `eventId`, il y a une campagne par e-mail : une autre commande passe, et le
  même message envoyé une 2e fois est bloqué (statut `blocked`, « duplicate in
  campaign »). Le SDK 6.2.0 a les deux champs (`TransactionalEmail`) ; le premier
  sans le second est refusé (`send-0012`). **Retenu** (D-48). Ce que cela laisse :
  - non écrit : la durée de la protection, son effet quand le 2e envoi part
    5 secondes après le 1er, la réponse de l'API au 2e (`DÉDUIT` : `success`) ;
  - une campagne est créée par e-mail : les statistiques par campagne du compte
    ne servent plus (`DÉDUIT`) ;
  - un e-mail bloqué est décompté des crédits du mois (écrit pour les blocages
    en général ; pour le doublon et la limite par jour : `DÉDUIT`) ;
  - rejouer à la main un e-mail accepté puis rejeté par la messagerie serait
    bloqué aussi (`DÉDUIT`).

### Savoir si l'e-mail est parti

- **Demander à Mailjet** : `GET /v3/REST/message?CustomID=<eventId>` est
  documenté et rend le `Status` (`queued`, `sent`, `blocked`…). Avec un
  `StateID` de 15, le message est bloqué comme doublon de campagne (« duplicate
  in campaign »). Le `CustomID` n'est rendu qu'avec `ShowCustomID=true`. Le temps
  avant qu'un message y apparaisse est `INCONNU` : « rien trouvé » ne prouve pas
  qu'il n'est pas parti. D'anciens tickets du SDK PHP signalent un filtre
  ignoré : comparer le `CustomID` reçu. Plus de code que la campagne, pour une
  réponse moins sûre.
- **Webhooks** (Event API) : Mailjet appelle une adresse à nous, à chaque
  événement (`sent`, `blocked`, `bounce`…). Il faut qu'elle soit joignable
  depuis Internet (HTTPS conseillé) : sans tunnel, inutilisable en local.
- **Attendre plus de 10 s** : aucun temps de réponse ni délai conseillé n'est
  publié (les exemples d'un tutoriel prennent 30 s). Cela réduit les cas sans
  réponse, sans les supprimer.
- **À essayer avec un vrai compte** (le bac à sable ne livre rien) : deux envois
  identiques à 5 s puis à 1 h, la réponse et le statut du 2e, le quota consommé,
  le délai avant que la recherche par `CustomID` les montre.

### Offre gratuite

- 6 000 e-mails par mois, **200 par jour**, 1 000 contacts, pas de
  téléchargement de templates. Au-delà de 200, l'e-mail attend en file, 3 jours
  au plus, puis est supprimé.
- Expéditeur à valider avant tout envoi : une adresse (lien reçu par e-mail ;
  l'adresse d'inscription l'est d'office) ou un domaine (enregistrement DNS ou
  fichier sur le site). Sinon erreur `send-0008` (403).
- Un compte neuf peut être bridé à **10 e-mails par heure** (« Test Mode »)
  jusqu'à la vérification des renseignements (réponse annoncée sous un jour
  ouvré), ou à une limite horaire levée après une semaine. **Créer le compte
  plusieurs jours avant la démonstration.**
- Clés : une clé principale et une de sous-compte. La validation d'un expéditeur
  vaut pour une clé.
- **Clé secrète** (lu le 23/12/2026) : la clé API principale est créée avec le
  compte, mais la clé secrète se génère à la main, sur la page
  <https://app.mailjet.com/account/apikeys>, et ne s'affiche qu'une fois. Perdue,
  elle se réinitialise ; tout ce qui utilisait l'ancienne doit alors recevoir la
  nouvelle.
- Envoyer depuis l'adresse d'une messagerie gratuite, faute de domaine à soi,
  risque d'arriver en indésirables. Deux choses jouent (lues le 23/12/2026) :
  - **ce que demande le domaine de l'expéditeur** (sa règle DMARC,
    `dig TXT _dmarc.<domaine>`) : rien pour outlook.com, outlook.fr et gmail.com
    (`none`, mais Google annonce `quarantine` pour Gmail) ; les indésirables pour
    proton.me, icloud.com, orange.fr et free.fr ; le refus pour yahoo.fr et
    laposte.net ;
  - **ce que fait la messagerie qui reçoit** : Gmail « might mark these messages
    as spam », et Microsoft 365 marque « spoofed » un e-mail qu'un service tiers
    envoie au nom d'un autre domaine.

  Premier essai conseillé : une boîte Outlook, avec l'expéditeur ajouté aux
  contacts de l'adresse qui reçoit (« less likely to be marked as spam »,
  Google). Si l'e-mail arrive en indésirables : un nom de domaine à soi, déclaré
  chez Mailjet. Rien n'est encore essayé.

### Erreurs : rejouer ou non

| Réponse | Exception du SDK (vue à l'essai) | Décision |
|---|---|---|
| 429 | `MailjetRateLimitException` | rejouer |
| 500, 503 | `MailjetServerException` | rejouer |
| délai dépassé, réseau | `MailjetClientCommunicationException` | rejouer (l'e-mail est peut-être parti : la protection par campagne doit bloquer le deuxième) |
| 400, message `Status: error` | aucune : lire le statut | DLQ |
| 400 global (JSON refusé) | `MailjetClientRequestException` | DLQ |
| 401 (clé fausse ou suspendue) | `MailjetUnauthorizedException`, sous-classe de `MailjetClientRequestException` | DLQ |
| 403 (expéditeur non validé) | `MailjetClientRequestException` | DLQ |
| 200, mais le corps est vide, coupé ou d'une autre forme | selon le cas, `MailjetClientRequestException` de statut 200, ou une erreur de lecture qui n'est pas une `MailjetException` | DLQ : l'e-mail est peut-être parti, regarder avant de le rejouer |

Les codes d'une erreur, comme `mj-0013` (adresse mal écrite) ou `mj-0015` (clé
fausse), sont expliqués dans la page `send-api-errors` citée aux sources.

Pour les réponses 400, 403 et 5xx, le message de l'exception est le corps brut
de la réponse, qui peut citer une adresse (code du SDK à l'étiquette 6.2.0,
`MailjetResponseUtil`) : ne pas l'écrire dans les logs ni dans `x-error`.

Mailjet conseille pour 429 un délai croissant avec une part d'aléa et un nombre
borné d'essais ; les seuils ne sont pas publiés. Ici, les 3 reprises à 5 s de la
[convention des messages](rabbitmq-spring.md) suffisent pour le POC ; après, le
message attend en DLQ.

### Template

| | Thymeleaf local | Template chez Mailjet (`TemplateID`, `TemplateLanguage`) |
|---|---|---|
| « Rendu depuis un template » (GF-62) | oui, par notre code | oui, par Mailjet |
| Test sans réseau | le texte final se vérifie | seulement les variables envoyées |
| Relu dans Git | oui | non |

**Recommandation** : Thymeleaf (`spring-boot-starter-thymeleaf`, Thymeleaf
3.1.7 avec Boot 4.2.1). `th:text` échappe le HTML (essai : un nom de produit
`<script>` sort en `&lt;script&gt;`) ; ne pas utiliser `th:utext`. L'objet est
du texte simple. Pas de version texte pour l'instant : elle sera à ajouter si les
e-mails arrivent en indésirables.

À `OrderPlaced`, la commande est créée mais **pas payée** : écrire « commande
reçue », pas « confirmée » ni « payée ».

### D'où vient l'adresse du client

`OrderPlaced` v1 porte le `customerId` (le `sub` Keycloak) et deux adresses
postales, mais pas l'adresse e-mail, et son `payload` refuse tout champ en plus
(`additionalProperties: false`).

Règle : les données « adéquates, pertinentes et limitées à ce qui est
nécessaire au regard des finalités » (minimisation, RGPD article 5, §1, c, sur
le site de la CNIL).

| Piste | Ce qu'elle règle | Ce qu'elle laisse |
|---|---|---|
| A. Adresse de démonstration fixe, par configuration | aucune donnée personnelle, aucun appel, marche Keycloak arrêté | pas l'adresse du client ; limite à écrire |
| B. API d'administration de Keycloak : `GET /admin/realms/{realm}/users/{sub}` avec un compte de service (`client_credentials`, rôle `view-users` de `realm-management`) | la vraie adresse, à jour, lue seulement au moment d'envoyer ; contrat inchangé | ce rôle lit **tous** les comptes ; un secret de plus ; realm (GF-30) à préparer ; Keycloak arrêté : reprises, puis DLQ, e-mail à rejouer à la main |
| C. Order ajoute l'adresse à l'événement depuis le token | aucun appel | changement du contrat et du code d'Order ; l'adresse est copiée dans l'outbox, la file, la DLQ (sans durée limite) et chez tout abonné d'`order.placed`, Saga comprise |
| D. Une table des contacts dans Notification, remplie par des événements | pas d'appel à l'envoi | aucun événement de compte n'existe ; une base et des données à tenir à jour |
| E. Commande « envoyer un e-mail » publiée par la Saga | un seul service décide du message | la Saga n'a pas plus l'adresse : revient à B ou C |

Le token du client ne peut pas être réutilisé plus tard par un consommateur
asynchrone : il expire et n'est pas dans le message (`DÉDUIT`).

**Retenu : A** (D-47), sans interface pour l'adresse tant qu'il n'y en a qu'une.
La suite est dans GF-101 : un compte créé pendant la démonstration reçoit
l'e-mail à son adresse. C est écartée.

Si B : la branche `main` de Keycloak annonce en plus un scope `kc-admin-api`
obligatoire pour ces appels (absent de l'étiquette 26.8.4, dernière version le
22/12) : vérifier selon la version déployée.

### Tester sans réseau

Le SDK a `ClientOptions.baseUrl`. Un `com.sun.net.httpserver.HttpServer` du JDK
sur `127.0.0.1`, port 0, suffit (essayé : corps envoyé, statuts 200, 400, 401,
403, 429, 500, 503, délai dépassé ; un seul appel reçu à chaque fois). Avec
`RestClient` : `MockRestServiceServer`. Le provider `mock` reste le défaut et
n'appelle rien.

Les variables sont dans `services/notification-service/env.example`. Les clés vont
dans un Secret ; les adresses réelles restent hors de Git aussi.

## Sources

Lues le 22/12/2026, sauf l'expéditeur et la clé secrète (23/12/2026).

- Clé secrète :
  <https://dev.mailjet.com/docs/content-api/authentication/basic-auth> (« you
  must generate a Secret Key within the user interface », « displayed to the user
  only once ») ; réinitialisation :
  <https://documentation.mailjet.com/hc/en-us/articles/360043227053-How-to-reset-my-Secret-Key>
  (extrait du moteur de recherche, page non ouverte : 403).
- Expéditeur : <https://support.google.com/a/answer/81126> (« Sending practices
  to avoid ») et
  <https://learn.microsoft.com/en-us/defender-office-365/anti-phishing-protection-spoofing-about>
  (« Partner messages marked as spoofed »).
- Maven Central : `maven-metadata.xml` et POM de `mailjet-client` 6.2.0.
- <https://github.com/mailjet/mailjet-apiv3-java> (code à l'étiquette 6.2.0,
  README, API GitHub).
- <https://dev.mailjet.com/docs/email-api/send-api-v31/sandbox.mode>,
  `…/send-api-v31/send-api-errors`, `…/send-api-v31/group-campaign`,
  `…/send-api-v3/tag-email-messages`,
  `…/email-api-overview/rate-limits`, `…/status-codes`, `…/authentication`,
  `…/senders-domains/sender-validation` ;
  <https://dev.mailjet.com/email/guides/send-api-v31/> (`TextPart`).
- Offre gratuite (article mis à jour le 09/12/2026) :
  <https://documentation.mailjet.com/hc/en-us/articles/19154256993051> ;
  comptes bridés : `…/articles/360042624754` ; domaine :
  `…/articles/360042561594` ; <https://www.mailjet.com/pricing/?currency=eur>.
- <https://api.osv.dev> (GHSA-ghc9-756g-vrcv).
- Code d'OkHttp, version 5.0.0-alpha.14 : `OkHttpClient.kt`,
  `RetryAndFollowUpInterceptor.kt`, `RealConnection.kt` (`isHealthy`).
- Keycloak : doc via Context7 (`/keycloak/keycloak`) et
  `docs/guides/server-admin/partials/realm-access/admin-api-audience.adoc`.
- CNIL : <https://www.cnil.fr/fr/reglement-europeen-protection-donnees/chapitre2>
  et <https://www.cnil.fr/fr/definition/minimisation>.
- Double envoi et suivi (lus le 23/12/2026), sous
  <https://dev.mailjet.com/docs/email-api/> : `send-api-v31/group-campaign`,
  `send-api-v31/tag-email-messages`, `webhooks/webhooks-overview`,
  `webhooks/event-types`, `tutorials/order-confirmation` ; la description de
  l'API <https://dev.mailjet.com/_bundle/openapi/openapi-mailjet.yaml>
  (`DeduplicateCampaign`, `GET /v3/REST/message`, `StateID`) ; centre d'aide, articles
  [360043578154](https://documentation.mailjet.com/hc/en-us/articles/360043578154)
  (« duplicate in campaign ») et
  [360046856653](https://documentation.mailjet.com/hc/en-us/articles/360046856653)
  (crédits des e-mails bloqués, 2023) ; tickets 57 et 201 de
  `mailjet/mailjet-apiv3-php` ;
  <https://github.com/Ankitz007/gold-brief> (projet tiers qui emploie une
  campagne par envoi, sans résultat d'essai publié).

## Limites

- Aucun appel au vrai Mailjet (le compte existe depuis le 23/12/2026) : clés,
  sandbox réel, délivrabilité et délai d'activation d'un compte neuf non vérifiés
  (`INCONNU` pour le délai, cherché dans le centre d'aide).
- Mailjet accepte-t-il un compte ouvert avec une boîte gratuite neuve :
  `INCONNU` (sa documentation pour développeurs n'en parle pas).
- L'appel par `RestClient` n'a pas été essayé.
- La piste B n'a pas été essayée contre un Keycloak.

## Pourra resservir pour

GF-62, GF-63, GF-67 (Secrets), GF-30 (realm, si piste B), GF-75 (données
personnelles).
