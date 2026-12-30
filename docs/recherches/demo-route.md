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

## Suite du 30/12/2026 : le fond de carte (GF-109)

Pour montrer ce trajet au client sans appeler un fournisseur de cartes (décision D-58), le site garde un dessin du centre de
Lille, `apps/customer-web/src/delivery/lille-streets.svg` (92 Ko, environ 44 Ko une fois compressé par nginx).

- **Contenu** : les rues, les parcs et l'eau d'OpenStreetMap entre 3,033 et 3,084 de longitude, 50,6264 et 50,6424 de
  latitude. Lus une fois par l'API Overpass, puis dessinés par `apps/customer-web/scripts/draw-lille-streets.mjs`.
- **Cadre élargi le même jour** (GF-118) : la carte occupe maintenant toute la page de suivi. Le premier cadre, juste autour du
  trajet, faisait 37 Ko.
- **Le trajet tombe sur les rues** : il ne s'écarte pas de plus de 8 m d'une rue dessinée, et il se lit bien sur la carte.
- **Licence** (ODbL) : la mention « © les contributeurs d'OpenStreetMap », avec un lien vers la page de licence, est permise
  à côté de la carte. Le site la met dans un coin de la carte.
- **Overpass refuse le nom que Node envoie de lui-même** (`User-Agent`, réponse 406) : le script en donne un autre.

## Sources

- [Serveur de démonstration d'OSRM](https://router.project-osrm.org/route/v1/driving/3.0697,50.6366;3.0535,50.6312?overview=simplified&geometries=geojson&steps=true),
  lu une fois le 23/12/2026.
- [API Overpass](https://overpass-api.de/api/interpreter), lue le 30/12/2026 ; la requête est dans le script.
- [Règles d'attribution de la fondation OpenStreetMap](https://osmfoundation.org/wiki/Licence/Attribution_Guidelines), lues le
  30/12/2026.

## Limites

- La simplification du trajet coupe les virages : de près, il quitte un peu la rue.
- Le dessin est figé au 30/12/2026, et ne vaut que pour ce trajet (dette DL-63 du livret).

## Pourra resservir pour

GF-59 (affichage du trajet sur le téléphone du livreur), et le jeu de données de la soutenance.
