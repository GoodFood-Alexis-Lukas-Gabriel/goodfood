# delivery-service

Commandes et règles : @README.md

- Tests : toujours sur un vrai MongoDB, jamais simulé.
- Une mission change de statut par les méthodes de `DeliveryStore`, jamais par une lecture suivie d'une écriture : la condition est dans la modification elle-même.
- Le changement de statut et son événement s'écrivent dans la même opération.
- Noms en anglais, documentation et commentaires en français, comme dans les autres services.
