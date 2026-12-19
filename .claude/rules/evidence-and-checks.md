# Preuves et vérifications

- Un README de squelette n'est pas une implémentation. Repérer les fichiers de build et les scripts réellement présents avant de proposer une commande ; ne pas inventer `npm test`, `mvn test` ni leur résultat.
- Ne jamais dire qu'un build, un test, un lint ou un déploiement existe ou passe sans l'avoir exécuté. Un contrôle ignoré ou une matrice vide ne prouve rien, et un manifeste ne prouve pas que le scaling marche.
- `bash .github/scripts/detect-modules.sh`, lancé depuis la racine avec `jq`, liste les modules reconnus. Ce n'est pas un test.
- Tester les comportements et les risques que la tâche touche : règles métier, autorisations, contrats, doublons, erreurs, reprise. Pour un changement de doc, vérifier les liens et la cohérence suffit.
- Ne jamais fabriquer de capture, de résultat ou de retour d'expérience.
- Ne pas désactiver un contrôle qualité pour obtenir une pipeline verte. Le faire taire sur une ligne (`@SuppressWarnings`, `#pragma warning disable`, `# noqa`, `eslint-disable`, `@ts-ignore`, `NOSONAR`) demande la raison écrite à côté.
