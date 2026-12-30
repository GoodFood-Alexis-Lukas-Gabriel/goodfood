# Itinéraire de démonstration à Lille

## Question

23/12/2026, pour GF-54 et la décision D-05 du [livret Scrum](../livret-scrum.md) : quelles coordonnées utiliser pour un trajet
fixe, réaliste et sans appel réseau pendant la démonstration ?

## Réponse

Un trajet en voiture de la place de la Gare à la rue des Stations, à Lille : 2 605,5 m, 470,6 s selon OSRM, 19 points après
simplification. Il passe par la rue Faidherbe, celle du restaurant dans l'exemple `create-delivery.v1.json`. Les points sont
recopiés dans `services/delivery-service/src/deliveries/demo_route.py`. Le service n'appelle jamais OSRM.

Les données viennent d'OpenStreetMap : les afficher demande de citer ses contributeurs. L'API renvoie donc cette mention avec
le trajet.

## Sources

- [Serveur de démonstration d'OSRM](https://router.project-osrm.org/route/v1/driving/3.0697,50.6366;3.0535,50.6312?overview=simplified&geometries=geojson&steps=true),
  lu une fois le 23/12/2026.

## Limites

- Le tracé suit les rues de loin : la simplification coupe les virages, et il n'a pas été regardé sur une carte.
- L'obligation de citer OpenStreetMap (licence ODbL) est écrite de mémoire.

## Pourra resservir pour

GF-54, GF-56 et GF-59 (affichage du trajet), et le jeu de données de la soutenance.
