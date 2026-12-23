# spring-cloud-gateway

Commandes et règles : @README.md

- CORS : réglé sur la chaîne de l'API, dans `SecurityConfiguration`, jamais par un bean `CorsConfigurationSource`. Spring l'appliquerait à toutes les chaînes, donc aussi aux pages de connexion de Keycloak (GF-29) : leur formulaire part avec `Origin: null`, il recevrait `403` et personne ne se connecterait.
- Protection CSRF : coupée exprès. Gardée, un `POST` sans jeton recevrait `403` au lieu de `401`.
- Page de déconnexion de Spring : coupée exprès. Gardée, elle répondrait `302` à `POST /logout`, sans demander de jeton.
