# Stripe : annuler un paiement autorisé

## Question

17/12/2026. Après un timeout de paiement, l'architecture dit « réessayer un
nombre limité de fois, puis annuler » (`docs/architecture-technique.md` §4). Un
timeout ne dit pas si le client a été débité. Peut-on, chez Stripe, autoriser
sans débiter, puis annuler pour que le client ne paie rien ? Sert à APP-4 et
APP-11 de `docs/test-strategy.md` (GF-73).

## Réponse

- Un PaymentIntent créé avec `capture_method=manual` autorise le montant sans le
  prélever ; le prélèvement se fait plus tard, par une capture.
- Un PaymentIntent s'annule (`POST /v1/payment_intents/{id}/cancel`) tant qu'il
  est dans un de ces statuts : `requires_payment_method`, `requires_capture`,
  `requires_confirmation`, `requires_action`, et rarement `processing`.
- En `requires_capture` (autorisé, pas encore prélevé), l'annulation rend
  automatiquement le montant bloqué. Après l'annulation, aucun autre débit
  n'est possible sur ce PaymentIntent.
- Avec `capture_method=automatic`, la carte est débitée dès la confirmation et le
  statut passe à `succeeded`, qui n'est pas annulable (vérifié le 23/12 dans la
  doc, pour GF-70 : https://docs.stripe.com/api/payment_intents/cancel).
- Une annulation d'un PaymentIntent déjà annulé ou non annulable renvoie une
  erreur : la compensation doit relire le statut avant d'annuler.
- Un paiement déjà débité se rembourse, en entier ou en partie (vérifié le 23/12,
  pour GF-104 : https://docs.stripe.com/refunds). Le client voit l'argent revenir
  « approximately 5-10 business days later » ; juste après le paiement, la ligne
  du débit peut disparaître de son relevé à la place. Les frais du paiement
  d'origine ne nous sont pas rendus. Un remboursement accepté peut encore échouer
  (carte ou compte fermé) : l'argent revient sur notre compte Stripe en 30 jours
  au plus, l'événement `refund.failed` le signale, et il faut rembourser le
  client autrement
  (https://docs.stripe.com/invoicing/automatic-reconciliation).
- Webhooks (vérifié le 17/12, pour APP-17) : un même événement peut arriver plus
  d'une fois, et parfois sous deux objets `Event` distincts ; Stripe conseille de
  garder les identifiants traités, ou l'identifiant de `data.object` avec
  `event.type`. La signature (`Stripe-Signature`) se vérifie avec la fonction
  des bibliothèques officielles (`constructEvent()`) : elle ne se fait que si
  notre code l'appelle.
- Webhooks sans adresse publique (vérifié le 18/12, pour APP-17) : `stripe
  listen --forward-to <adresse locale>` ouvre une connexion directe avec Stripe
  et renvoie les événements vers un service local, sans endpoint à déclarer
  dans le tableau de bord. Il affiche un secret de signature (`whsec_…`) à
  donner à l'application. `--events` limite les types d'événements reçus, mais
  « You will receive events for all interactions on your Stripe account; there
  is currently no way to limit events to only those that a specific user
  created » : deux lancements sur le même compte de test reçoivent les
  événements l'un de l'autre.
- Ce que prouve la signature (vérifié le 18/12) : Stripe signe chaque webhook
  avec le secret de l'endpoint (`whsec_…`, donné par `stripe listen` en local)
  et met un horodatage dans `Stripe-Signature`, couvert par la signature. Les
  bibliothèques refusent par défaut un webhook signé il y a plus de 5 minutes :
  un webhook intercepté ne peut pas être rejoué plus tard. La doc ne décrit pas
  d'autre moyen d'authentifier un webhook (jeton ou en-tête à nous) : non
  vérifié qu'il n'en existe pas. Source : https://docs.stripe.com/webhooks
  (« Preventing replay attacks ») et https://docs.stripe.com/events/set-up-events.
- Un webhook peut-il porter un jeton Keycloak ? (vérifié le 18/12) : un
  endpoint de webhook Stripe n'a que son adresse (`url`), ses événements
  (`enabled_events`), `connect`, une description, des métadonnées, une version
  d'API et son secret de signature (`secret`, « used to generate webhook
  signatures ») : aucun champ pour un en-tête ni un jeton
  (https://docs.stripe.com/api/webhook_endpoints/create). Côté Keycloak, un
  compte de service obtient son jeton en appelant lui-même le token endpoint
  (`grant_type=client_credentials`, avec son identifiant et son secret), et ce
  jeton expire (`expires_in`, 60 s dans l'exemple de la doc) : doc Keycloak via
  Context7 (`/websites/keycloak`, `server_admin`, « service account »). Stripe
  ne fait pas cet appel, donc ne peut pas présenter de JWT Keycloak (`DÉDUIT`).
- Pourquoi Stripe conseille les webhooks (vérifié le 18/12) : écouter
  `payment_intent.succeeded` plutôt qu'attendre la réponse du navigateur, car
  « the customer could close the browser window or quit the app before the
  callback executes, and malicious clients could manipulate the response ».
  Sans webhook, le serveur doit relire lui-même le statut du PaymentIntent.
- Bacs à sable (« sandboxes », vérifié le 18/12) : un sandbox est un
  environnement de test isolé, avec ses propres clés d'API et ses propres
  objets. Un compte peut en avoir jusqu'à cinq, et Stripe conseille « separate
  general sandboxes for local development and continuous integration (CI) so
  automated tests don't affect your settings or data ». Ils remplacent l'ancien
  mode Test (« legacy test mode »). La Stripe CLI y accède, et prend sa clé par
  `--api-key` ou la variable `STRIPE_API_KEY` (utile en conteneur). Un sandbox
  isole les données et les événements, pas le réseau : Stripe ne joint toujours
  pas une machine sans adresse publique, d'où `stripe listen` (`DÉDUIT`).

- Rejouer une clé d'idempotence (vérifié le 23/12, pour GF-47) : l'API v1 rend la
  première réponse enregistrée, même une erreur 500, sans la mettre à jour. Une
  réponse « autorisé » rejouée peut donc être périmée : il faut relire le
  PaymentIntent. La clé est gardée au moins 24 heures ; ensuite, la même demande
  peut créer un second paiement.
- Requête POST sans clé d'idempotence (vérifié le 24/12, pour GF-47) :
  `stripe-python` en met une neuve à chaque appel. Payment confirme donc sans
  clé, pour qu'une erreur 500 ne soit pas rejouée à chaque essai.
- Refus sans `decline_code` (vérifié le 24/12) : une carte expirée
  (`pm_card_chargeDeclinedExpiredCard`), un CVC faux ou une erreur de traitement
  n'ont que le champ `code`.
- Durée d'une autorisation (vérifié le 23/12) : un PaymentIntent non capturé est
  annulé au bout de 7 jours par défaut.
- Paiement sans le client devant l'écran (vérifié le 23/12) :
  `error_on_requires_action=true` transforme une demande 3-D Secure en refus
  (`authentication_required`) au lieu d'attendre une action.
- Bibliothèque Python 17.1.0 (lu dans son code le 23/12) : délai de 80 s par appel
  et 2 nouveaux essais par défaut ; Payment règle les deux lui-même.
- `payment_method_types` refusé (essayé le 24/12, avec le sandbox de Lukas,
  `stripe-python` 17.1.0, version d'API `2026-11-18.endive`) : créer un
  PaymentIntent avec `payment_method_types=["card"]` rend `400`
  (`InvalidRequestError`, « The `payment_method_types` parameter is no longer
  supported. Payment methods are now managed from your Dashboard settings »).
  Le même appel avec `automatic_payment_methods={"enabled": true,
  "allow_redirects": "never"}` à la place est accepté, puis `confirm` rend
  `succeeded` avec `pm_card_visa`. Corrigé dans Payment le 31/12 : jusque-là,
  chaque paiement Stripe échouait. Une demande mal formée
  (`InvalidRequestError`) est une `StripeError`, donc Payment la traite en
  erreur passagère : 3 nouveaux essais, puis `UNAVAILABLE`.
- Moyens de paiement gérés par Stripe (lu le 31/12) :
  `automatic_payment_methods` accepte ceux qui sont activés dans le tableau de
  bord du compte. `allow_redirects=never` écarte ceux qui envoient le client sur
  un autre site, et permet de confirmer sans `return_url`.

## Sources

- Documentation Stripe, via Context7 (`/websites/stripe`), le 17/12/2026 :
  - https://docs.stripe.com/api/payment_intents/cancel : statuts annulables,
    remboursement automatique du montant bloqué en `requires_capture`.
  - https://docs.stripe.com/payments/place-a-hold-on-a-payment-method :
    `capture_method=manual`, annulation de l'autorisation.
  - https://docs.stripe.com/refunds : section « Cancel a payment ».
  - https://docs.stripe.com/events/manage-webhook-endpoints : événements en
    double, vérification de la signature.
- Documentation Stripe, via Context7 (`/websites/stripe`), le 18/12/2026 :
  https://docs.stripe.com/payments/finalize-payments-on-the-server,
  https://docs.stripe.com/payments/payment-intents/verifying-status,
  https://docs.stripe.com/testing/overview, https://docs.stripe.com/keys et
  https://docs.stripe.com/testing-use-cases.
- Documentation Stripe et `stripe-python`, via Context7 (`/websites/stripe`,
  `/stripe/stripe-python`), le 23/12/2026 :
  https://docs.stripe.com/api/idempotent_requests,
  https://docs.stripe.com/error-low-level,
  https://docs.stripe.com/api/payment_intents/capture et
  https://docs.stripe.com/payments/without-card-authentication.
- Documentation Stripe et `stripe-python`, via Context7, le 24/12/2026 :
  https://docs.stripe.com/testing et
  https://github.com/stripe/stripe-python/blob/master/stripe/_api_requestor.py.
- Documentation Stripe, le 31/12/2026 :
  https://docs.stripe.com/payments/payment-methods/dynamic-payment-methods,
  https://docs.stripe.com/payments/payment-methods/integration-options et
  https://docs.stripe.com/upgrades/manage-payment-methods.
- Stripe CLI, wiki « Using Stripe API Keys » et « Using with Docker », le
  18/12/2026.
- Stripe CLI, via Context7 (`/stripe/stripe-cli`), le 18/12/2026 : wiki
  « Listen command » (https://github.com/stripe/stripe-cli/wiki/Listen-command).

## Limites

- Non vérifié : la durée de 7 jours dans un sandbox, et selon le réseau de carte.
- Non essayé contre le vrai Stripe au 23/12 : aucune clé de sandbox disponible.
  Premier essai le 24/12 : voir `payment_method_types` ci-dessus.
- Non vérifié : les webhooks émis lors d'une annulation.

## Pourra resservir pour

- GF-73 (APP-4, APP-11, APP-17), GF-47, la Saga et Payment (compensations).
