# Gestion des risques : ce que le cours apporte au registre du POC

## Question

Date : 2026-12-13. Quelle technique de gestion des risques les cours de gestion de projet de Gabriel enseignent-ils, et comment la faire tenir à 3 sur un POC de quelques semaines ?

Pourquoi : les consignes du bloc 3 (§3) demandent « L'analyse des risques et mise en place d'une technique de gestion des risques ou de gestion des incidents de sécurité » et d'expliquer comment l'approche « s'intègre dans une démarche d'amélioration continue ». La grille attend que la politique de sécurité « prend en compte le principe d'amélioration continue ». La démarche DevSecOps est traitée à part (`devsecops.md`) ; ici, seulement la technique de risques et le registre de `docs/pilotage-soutenance.md` §4.

## Réponse (pistes, aucune n'est une décision)

### Ce que le cours enseigne (résumé)

1. **Définition** : un risque est un événement futur incertain ; un incident déjà arrivé sort du registre et devient un incident à traiter (QCM du cours).
2. **Cycle en 5 temps** (PMP, diapo 154) : identifier, évaluer, prioriser, traiter, suivre. Le PMP le détaille en 7 étapes (diapo 153) : planifier la gestion, identifier, analyser, prioriser, planifier les réponses, les appliquer, surveiller et réévaluer.
3. **Identification** : trois angles, les objectifs (périmètre, délais, qualité, coûts, satisfaction), les ressources (humaines, techniques, financières, fournisseurs, informations) et les menaces (internes, externes, technologiques dont la cybersécurité, légales). Sources : brainstorming, retours d'expérience, analyse de documents, check-lists, revues (Suivi 14 ; PMP 145). Un registre type porte : ID, risque, catégorie, causes, événement, impacts (PMP 145).
4. **Qualification, deux outils** :
   - matrice probabilité × impact, échelles 1 à 5, score de 1 à 25. Niveaux donnés : 1-4 faible, 5-12 modéré, 13-19 élevé, 20 et plus critique (Suivi 15) ; une autre diapo coupe à 1-4, 5-9, 10-15, 16-25 (Suivi 16). Probabilité donnée en tranches (très faible : 20 % ou moins, jusqu'à 80 % ou plus) ;
   - AMDEC : criticité = Gravité × Occurrence × Détection, notes de 1 à 10, seuils 40 / 80 / 150 (Suivi 18 ; PMP 150), avec un tableau par phase de projet et une colonne « dispositif actuel de détection ».
5. **Stratégies face à un risque** : éviter (ou refuser), atténuer (réduire), transférer, accepter ; supprimer la cause est une cinquième voie dans le support Suivi. Pour les opportunités : exploiter, renforcer, partager (PMP 148, Suivi 19).
6. **Plan de réponse** : par risque, stratégie, actions, responsable, échéance, indicateur, statut, plus des déclencheurs et un plan de contingence (PMP 148, Suivi 15 et 19). Le plan est « un document vivant ».
7. **Suivi** : revue du registre à chaque comité et jalon, indicateurs (nombre de risques ouverts ou fermés, part des risques élevés, tendance, actions tenues), clôture d'un risque quand le niveau résiduel est acceptable, leçons apprises (PMP 149 et 153).
8. **Analyse quantitative** (Monte Carlo, arbres de décision, PMP 147) : hors de portée d'un POC de 3 personnes.
9. **Exemple de classe** (CESIBouffe, AMDEC d'étudiants) : 24 modes de défaillance, un responsable et une échéance pour les plus critiques, dont des risques de sécurité (fuite de données, accès au back-office).

### Déjà dans `docs/` (observé)

Registre de 9 risques R-01 à R-09 (`livret-scrum.md` §7) : probabilité et impact en F/M/É, mesure préventive, plan de secours, statut ; la colonne responsable est vide partout. `pilotage-soutenance.md` §4 exige les mêmes cinq champs par risque. Les 9 risques sont de livraison ou de démonstration ; aucun ne parle de jeton, d'accès, de secret ou de dépendance vulnérable.

### Pistes pour goodfood

- **A, score chiffré.** On pourrait lire F/M/É comme 1/2/3 et classer par produit (1 à 9), ou passer à 1-5 comme le cours. `DÉDUIT` : le registre actuel donne déjà tout pour calculer le score sans nouvelle colonne de données. Critère : analyse des risques (consignes §3).
- **B, stratégie nommée.** Ajouter une colonne « stratégie » (éviter, réduire, transférer, accepter). `DÉDUIT` : R-03 Stripe, le Mock réduit ; R-04 Mailjet, « bonus non bloquant » ressemble à accepter ou éviter ; R-09, les données locales réduisent. Critère : technique de gestion des risques.
- **C, risques de sécurité.** Chercher par les trois angles du cours (la catégorie « menaces technologiques et légales » couvre cybersécurité et conformité), par exemple : secret ou JWT commité, dépendance vulnérable, accès entre services, données personnelles (RGPD). Critère : politique de sécurité ; lien avec `devsecops.md`.
- **D, catégories.** Taguer chaque risque (organisationnel, technique, fournisseur, données, conformité) pour repérer ce qui manque, comme le fait le cours pour l'ERP.
- **E, plan limité aux plus hauts.** Un plan de réponse (responsable, échéance, indicateur, déclencheur) seulement pour les 3 à 5 risques au score le plus haut, plutôt que pour les 9.
- **F, rythme de revue.** Relire le registre à chaque Sprint Review ou Rétrospective, avec une date de dernière revue, ajouter les risques nouveaux et les incidents survenus, fermer un risque quand son niveau résiduel est acceptable. Critère : amélioration continue (consignes §3, grille ; le cours rattache la boucle au PDCA).
- **G, AMDEC légère.** La détectabilité apporte quelque chose de neuf : « le voit-on arriver ? » (ex. : un secret commité est détecté par gitleaks, un Saga bloquée par les métriques). Piste : n'en faire une que pour les risques de sécurité et d'exploitation, pas pour les 9 ; le calcul G × O × D sur 10 est lourd pour 3 personnes.
- **H, « 5 pourquoi » après un incident** (Suivi 20) : une chaîne de questions jusqu'à la cause racine, avec actions correctives, utilisable pour une panne de démo ou un échec de pipeline. À rapprocher de `lessons-learned.md`.

## Sources

Cours (chemins relatifs au dossier de cours) :
- `B2_Cours/Management/Plan de Management de projet.pptx` : diapos 144 à 156 (chapitre « Management des risques » : identification 145, qualitatif 146, quantitatif 147, réponses 148 et 149, AMDEC 150-151, atelier 152, synthèse 153-154, QCM 155-156) ; diapo 9 (le chef de projet identifie les risques juridiques, assure la conformité, travaille avec DPO et juristes).
- `B2_Cours/Management/SUIVI, Clôture et capitalisation des projets.pptx` : diapos 13 à 17 (identification 14, qualification 15, matrice 16, atelier 17), diapos 18 à 21 (AMDEC, prévention, 5 pourquoi, Ishikawa).
- `B2_Cours/Management/Travail/AMDEC_CESIBouffe_V3.pptx` et `PMP_CESIBouffe_V3.pptx` : exemple d'étudiants (G × F × D, seuils, plan d'action).

Dépôt (lu) : `docs/pilotage-soutenance.md` §4, `docs/livret-scrum.md` §7, `Consigne_Bloc3/` (consignes §3 ; grille `.xlsx`, chaînes de texte).

## Limites

- Transcriptions de diapositives en image faites par un agent : relire la diapositive d'origine avant de citer un chiffre en soutenance.
- À vérifier : l'image de la diapo 144 du PMP (ouverture du chapitre risques) montre un processus de maîtrise des coûts, sans lien visible avec les risques.
- À vérifier : la diapo 15 du support Suivi donne « 126 – 125 » pour le niveau critique, incohérent avec le seuil précédent (76 à 125).
- Les seuils du cours se contredisent d'une diapo à l'autre (matrice : 13 ou 10 pour « élevé » ; AMDEC : échelle 1-5 sur Suivi 15, 1-10 sur Suivi 18 et PMP 150) ; l'AMDEC CESIBouffe est un travail d'étudiants, ses seuils ne sont pas une norme.
- Non couvert : `Project Management J1.pdf` (rien sur les risques) ; l'étude de cas du dossier `Gestion Projet/` (non lue) ; les diapos Suivi 22 à 73 (QQOQCCP, clôture, REX) vues pour 20-21 seulement ; aucune norme externe (ISO 27005, EBIOS) ; `docs/qualite-exploitation.md` non lu en entier.
- La grille n'a été lue que par ses chaînes de texte, sans les poids.

## Pourra resservir pour

- Critère de la grille « politique de sécurité » avec amélioration continue, et consignes §3 (analyse et technique de gestion des risques) : pistes A à C, F.
- `docs/livret-scrum.md` §7 (responsables vides, nouvelles colonnes) et `docs/pilotage-soutenance.md` §4 ; Rétrospective et Sprint Review (piste F).
- Section sécurité de la présentation, avec `devsecops.md` ; bilan « points forts et axes d'amélioration » avec `lessons-learned.md`.
