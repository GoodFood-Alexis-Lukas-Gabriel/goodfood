# Delivery Service — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/plan-realisation.md).

- Missions, positions GeoJSON et historique MongoDB ; section 2.6 du plan. Stack et transport temps réel encore à décider.

- Consommer `CreateDelivery`, publier `DeliveryCreated` et `DeliveryCompleted` sans créer de mission en double.

- Statuts prévus : `AVAILABLE`, `ACCEPTED`, `PICKED_UP`, `IN_TRANSIT`, `DELIVERED`. Empêcher deux livreurs d’accepter la même mission.

- Protéger l’émission GPS par le rôle `COURIER` et l’affectation à la mission ; restreindre aussi la consultation du suivi au client autorisé.

- Conserver coordonnées et heure de collecte, index `2dsphere`, dernière position et historique. Vérifier l’ordre des coordonnées dans le contrat GeoJSON.

- L’itinéraire et les positions peuvent être simulés ; leur transmission, stockage et restitution doivent fonctionner. Demander le transport retenu avant de le mettre en place.

- Verifier concurrence, droits, doublons et reconnexion ; faire expliquer comment une position du mobile devient visible côté client.
