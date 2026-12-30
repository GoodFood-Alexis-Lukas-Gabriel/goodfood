# delivery-service

Commandes et règles : @README.md

- Tests : toujours sur un vrai MongoDB et un vrai RabbitMQ, jamais simulés.
- Une mission change de statut par les méthodes de `DeliveryStore`, jamais par une lecture suivie d'une écriture : la condition est dans la modification elle-même.
- Le changement de statut et son événement s'écrivent dans la même opération.
- Chaque route déclare ses rôles avec `allow_roles`. Le livreur est toujours celui du jeton, jamais un paramètre de la requête.
- Une route ajoutée ou changée se reporte dans `apis/openapi/delivery-service.v1.json`.
- Noms en anglais, documentation et commentaires en français, comme dans les autres services.
