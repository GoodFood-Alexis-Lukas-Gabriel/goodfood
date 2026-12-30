# spring-cloud-gateway

Commandes et règles : @README.md

- Deux chaînes de sécurité, dans `SecurityConfiguration` : les pages de connexion de Keycloak d'abord, l'API ensuite. Ne rien ajouter à la première. Avec le CORS de l'API ou la protection CSRF, le formulaire de connexion recevrait `403` (il part avec `Origin: null`) et personne ne se connecterait.
- `keycloak.public-paths`, dans `application.yaml`, donne les chemins de cette première chaîne et de sa route. Ne pas l'élargir : `/admin` et `/realms/master` deviendraient publics.
- CORS : réglé sur la chaîne de l'API, jamais par un bean `CorsConfigurationSource`, que Spring donnerait d'office à chaque chaîne.
- Protection CSRF de l'API : coupée exprès. Gardée, un `POST` sans jeton recevrait `403` au lieu de `401`.
- Page de déconnexion de Spring : coupée exprès. Gardée, elle répondrait `302` à `POST /logout`, sans demander de jeton.
