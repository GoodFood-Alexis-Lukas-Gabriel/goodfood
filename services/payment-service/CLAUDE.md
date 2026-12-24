# payment-service

Commandes et règles : @README.md

- Tests : toujours sur un vrai PostgreSQL, jamais SQLite, et un vrai RabbitMQ, jamais simulé.
- Un `Payment` se crée avec `Payment.start` et change de statut avec `record_result` ou `give_up`, pas en modifiant ses champs.
- Une règle du modèle que PostgreSQL peut vérifier a aussi sa contrainte en base.
- Noms en anglais, documentation et commentaires en français, comme dans Catalog et Order.
