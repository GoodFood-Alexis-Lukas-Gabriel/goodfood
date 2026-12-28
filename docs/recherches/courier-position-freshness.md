# Livreur sans nouvelles : quand juger sa position trop ancienne

## Question

26/12/2026, pour GF-32 : le client suit son livreur sur une carte. Si le téléphone du livreur n'envoie plus sa position,
que montrer au client, et au bout de combien de temps ? Que font les autres plateformes ?

## Réponse

**Retenu** : un petit badge « live » discret, rouge quand les positions arrivent régulièrement, gris quand le suivi a un
souci, avec l'heure de la dernière position toujours à côté, et sans message d'erreur (décision D-49 du
[livret Scrum](../livret-scrum.md)).

**Proposé pour commencer**, à confirmer en faisant la page de suivi (GF-56) et l'appli du livreur (GF-59) : la durée, les
mots et le cas sans badge.

| Dernière position (`lastPosition.recordedAt`) | Badge | À côté |
|---|---|---|
| Il y a moins de 30 s | rouge, « En direct » | son heure |
| Il y a plus de 30 s, que le flux soit ouvert ou coupé | gris, « Hors direct » | « Dernière position à 14 h 32 » |
| Aucune, ou commande livrée | pas de badge | |

- **Une seule règle suffit** : téléphone muet, flux coupé ou service en panne, la dernière position vieillit dans les trois
  cas, et le badge devient gris. Il redevient rouge dès qu'une position récente arrive.
- **L'appli recalcule cet âge elle-même**, avec une minuterie : quand le téléphone se tait, aucun message ne vient lui dire
  de passer au gris.
- **Les mots changent avec la couleur**, pour une personne qui ne distingue pas le rouge du gris.
- **30 s** : trois envois manqués si le téléphone envoie sa position toutes les 10 s, comme le SDK chauffeur de Google. À
  régler sur la fréquence d'envoi de l'appli du livreur.
- Nash fait presque pareil, à 15 min : « Location Not Live » remplace « Last Updated: … ».

Position jugée ancienne, ailleurs :

| Plateforme | Au bout de | Ce qui se passe |
|---|---|---|
| Shipday | 2 min | Le livreur passe en rouge, sur l'écran de celui qui répartit les courses |
| Nash | 15 min | « Location Not Live » remplace « Last Updated: … » : avant, on voit l'heure de la dernière position |
| Radar | 3 min | Rien de visible : un message silencieux réveille le téléphone |
| Google Fleet Engine | 5 min | Le véhicule n'est plus proposé pour une course |
| Traccar | 10 min | L'appareil passe à l'état inconnu |
| Google, carte de suivi | 24 h, réglable | Le véhicule disparaît de la carte |

- Aucune source lue ne juge une position trop ancienne avant 2 minutes. Shipday vise une position de 30 à 60 s pour un
  livreur en mouvement : c'est la fraîcheur voulue, pas le moment d'alerter. Notre badge gris n'est pas une alerte : il dit
  seulement que la position n'est plus en direct.
- Envoi de la position : toutes les 10 s par défaut avec le SDK chauffeur de Google, qui demande au moins un envoi par
  minute et au plus un toutes les 5 s. Vers leurs partenaires, Uber Direct l'envoie toutes les 20 s et DoorDash toutes les
  30 s.
- Carte du client : celle de Google relit la position toutes les 5 s.

## Sources

Lues le 26/12/2026, chiffres relus dans la page, sauf Uber et Radar (lus à travers un outil qui résume la page).

- [Shipday](https://www.shipday.com/post/real-time-gps-tracking), blog du vendeur : « a point older than 2 minutes should be
  treated as stale ».
- [Nash](https://help.usenash.com/articles/2466338116-track-a-delivery-on-the-map) : « nothing in the last 15 minutes — it
  shows Location Not Live ».
- [Radar](https://docs.radar.com/sdk/tracking.md) et [Traccar](https://www.traccar.org/configuration-file/).
- Google Fleet Engine : [envoi par défaut](https://developers.google.com/maps/documentation/mobility/fleet-engine/essentials/vehicles-intro),
  [bornes](https://developers.google.com/maps/documentation/mobility/fleet-engine/essentials/vehicles/on-demand-update-vehicle),
  [véhicule écarté](https://developers.google.com/maps/documentation/mobility/fleet-engine/reference/trips/rpc/maps.fleetengine.v1),
  [carte de suivi](https://developers.google.com/maps/documentation/javascript/reference/journey-sharing-fleet-tracking-odrd).
- [Uber Direct](https://developer.uber.com/docs/deliveries/faq) et
  [DoorDash Drive](https://developer.doordash.com/docs/drive/reference/webhooks).

## Limites

- Aucun seuil publié trouvé pour ce que voit le client d'Uber Eats, DoorDash, Deliveroo, Just Eat ou Lyft.
- Rien n'est essayé avec un vrai téléphone : l'appli du livreur n'existe pas encore, et sa fréquence d'envoi n'est pas
  choisie. Le simulateur de Delivery envoie une position toutes les 2 s.
- L'heure du relevé vient du téléphone du livreur, et son âge se calcule avec l'horloge de l'appareil du client : si l'une
  des deux est décalée, le badge se trompe d'autant.

## Pourra resservir pour

GF-56 (page de suivi), GF-59 (envoi de la position par l'appli du livreur), GF-60.
