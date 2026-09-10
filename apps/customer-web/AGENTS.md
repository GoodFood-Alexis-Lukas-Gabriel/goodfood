# Application client React — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/plan-realisation.md).

- Lire la section 2.7 : connexion, catalogue, panier, commande, choix du provider de démo si exposé, statut et suivi livraison.

- Lire les contrats OpenAPI et passer par la gateway ; demander les routes absentes au lieu d’en inventer.

- Distinguer authentification, affichage des droits et autorisation côté backend. Ne pas placer de secret serveur dans le frontend.

- Prévoir chargement, erreurs et contrôles d’accessibilité ; vérifier le parcours sans appel manuel à l’API.

- Le montant affiché ne remplace pas la validation serveur. Le suivi doit utiliser le transport retenu avec l’équipe Delivery.

- Faire expliquer le chemin d’une commande de l’écran jusqu’à la Saga ; détecter les scripts réels avant toute commande Node.
