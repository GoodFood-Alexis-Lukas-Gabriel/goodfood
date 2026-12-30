# Suivi temps réel de la livraison : WebSocket, SSE ou polling

## Question

23/12/2026, pour GF-50 (SSE choisi ensuite : décision D-04 du [livret Scrum](../livret-scrum.md)) : par quel canal envoyer la position du livreur au client, à travers
Spring Cloud Gateway, avec un service Django ?

## Réponse

Piste recommandée : **SSE, avec repli par polling**. Le flux ne va que du serveur vers le client.

| | SSE | WebSocket | Polling seul |
|---|---|---|---|
| Django | `StreamingHttpResponse` avec un itérateur asynchrone, sous un serveur ASGI | Bibliothèque Channels et serveur ASGI ; Redis pour diffuser entre plusieurs pods | Une route GET ordinaire |
| Gateway | Route HTTP ordinaire ; lever `response-timeout` sur cette route | Route `ws://` à part | Rien |
| JWT | En-tête `Authorization`, si le client lit le flux avec `fetch` | Le navigateur ne peut pas ajouter cet en-tête : passer le jeton autrement | En-tête `Authorization` |
| Limite | Une connexion ouverte par client | La plus de pièces à installer et à tester | Retard d'un intervalle, requêtes inutiles |

- **WSGI ne convient pas au SSE** : chaque flux occupe un worker pendant toute sa durée. Payment tourne sous waitress (WSGI) ;
  Delivery demanderait donc un autre serveur.
- **Sans Redis** : chaque connexion SSE peut relire la dernière position dans MongoDB à intervalle régulier. Cela marche avec
  plusieurs pods.
- **Repli** : la route « dernière position », déjà demandée par GF-52, sert au polling.
- **Critère d'acceptation** : GF-53 demande un flux et un repli par polling. Le polling seul n'y répond pas.

MongoDB : `with_transaction` demande un replica set. Garder la mission et ses événements dans un seul document l'évite.

## Sources

Lues avec Context7 le 23/12/2026 :

- Django, [`StreamingHttpResponse`](https://docs.djangoproject.com/en/6.1/ref/request-response/) (page de la version 6.1) : SSE
  possible sous ASGI, worker bloqué sous WSGI.
- Django Channels, [introduction](https://github.com/django/channels/blob/main/docs/introduction.rst) et
  [déploiement](https://github.com/django/channels/blob/main/docs/deploying.rst) : la « channel layer », avec Redis, relie
  plusieurs processus ; elle est facultative.
- Spring Cloud Gateway,
  [délais](https://github.com/spring-cloud/spring-cloud-gateway/blob/main/docs/modules/ROOT/pages/spring-cloud-gateway-server-webflux/http-timeouts-configuration.adoc)
  et [WebSocket](https://github.com/spring-cloud/spring-cloud-gateway/blob/main/docs/modules/ROOT/pages/spring-cloud-gateway-server-webflux/global-filters.adoc) :
  `response-timeout: -1` par route, route `ws://`. Le code de la version MVC transmet `text/event-stream` au fil de l'eau.
- Uvicorn, [`server.py`](https://github.com/kludex/uvicorn/blob/main/uvicorn/server.py) : un flux SSE ouvert retient l'arrêt du
  serveur jusqu'à `timeout_graceful_shutdown`, sans limite par défaut. Il faut donc le régler.
- PyMongo, [transactions](https://www.mongodb.com/docs/languages/python/pymongo-driver/current/crud/transactions/).

## Limites

- Rien n'a été essayé à travers la gateway, qui n'existe pas encore. Le flux seul est testé dans Delivery Service (GF-53).
- De mémoire, sans source lue : ni `EventSource` ni `WebSocket` n'acceptent d'en-tête `Authorization` dans un navigateur, et
  les transactions MongoDB exigent un replica set.
- La lecture d'un flux avec `fetch` dans React Native n'a pas été vérifiée. Elle ne sert que si le mobile affiche le suivi,
  ce qui n'est pas prévu : le mobile est celui du livreur.

## Pourra resservir pour

GF-32 (route de la gateway), GF-50, GF-52, GF-53, et le test AUTH-5 de la [stratégie de tests](../test-strategy.md).
