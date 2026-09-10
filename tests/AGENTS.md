# Tests transverses et preuves — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../docs/qualite-exploitation.md).

- Lire le README du dossier concerné : `integration/`, `end-to-end/`, `performance/` ; les tests unitaires restent proches des modules.

- Partir d’un critère d’acceptation et expliquer quel défaut le test doit révéler. Ne pas remplacer le composant que le test prétend vérifier par un mock.

- Parcours nominal : environnement vierge, Keycloak, catalogue, commande Mock, mission acceptée, GPS transmis, livraison, Saga clôturée.

- Couvrir selon la tâche paiement refusé, doublons, autorisations, concurrence et reprise après panne. Scénarios déterministes et providers locaux en CI.

- Charge : demander cible et critères non décidés ; conserver latences, erreurs, ressources et évolution HPA. Ne pas inventer de seuil de réussite.

- Indiquer commande, environnement, résultat observé et limites. Un script absent, un test ignoré ou non exécuté reste explicitement non vérifié.
