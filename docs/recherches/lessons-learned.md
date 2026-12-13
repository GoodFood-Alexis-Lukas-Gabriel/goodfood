# Retour d'expérience, suivi et organisation d'équipe (cours)

## Question

Date : 2026-12-13 (complétée le même jour avec les diapositives transcrites). Que disent les cours sur l'organisation d'une petite équipe, son suivi, la clôture et la capitalisation de l'expérience, et qu'est-ce qui manque encore à `docs/` pour la soutenance ?

Critères visés (mot pour mot) :
- Grille : « comment le groupe s'est organisé » ; « Un bilan faisant apparaitre les points forts et les axes d'amélioration du groupe est présenté » ; « Réaction face à un imprévu » ; « les métiers nécessaires [...] sont décrits. Les interactions entre ces métiers sont expliqués ».
- Consignes §4 : « répartition des rôles et des tâches sans oublier les outils collaboratifs » ; en conclusion, « retour d'expérience sur la dynamique du groupe », avec « les difficultés rencontrées, les solutions mises en place, les axes d'amélioration ». §1 : métiers et interactions.

## Réponse

Observé dans le dépôt (`docs/pilotage-soutenance.md` §2, `docs/livret-scrum.md`) : 4 rôles Scrum « à désigner » (§1), Daily à 5 questions, registre des obstacles O-xx (§6), registre des risques (§7), tableau de rétrospective par sprint, §9 « axes d'amélioration consolidés » (A-xx), annexe de preuves (§10, avec « Burndown / vélocité »). Le cadre existe ; le contenu est encore « à compléter ».

Ce que les cours ajoutent (pistes, pas des décisions). Ce qui vient du cours est résumé ; le reste est marqué `DÉDUIT`.

**A. Clore et faire le bilan**
1. **Le bilan en 5 temps** (Suivi, diapo 28) : débriefer avec les parties prenantes (objectifs de départ, ce qui a marché, ce qui a été dur, causes des écarts) ; mesurer avec des KPI (délai, qualité, satisfaction...) ; revoir planning, qualité et risques ; noter les évolutions futures du livrable ; communiquer et archiver. Piste : en faire le plan de la partie « bilan » de la soutenance. `DÉDUIT` : « évolutions futures » = ce que le POC ne couvre pas (déjà dans les limites du livret §8). Critère : bilan points forts / axes.
2. **Un REX à trois colonnes** (diapo 29) : chaque pratique est classée « à intégrer », « à favoriser » ou « à ne pas renouveler » (exemples du cours : implication des parties prenantes, communication, planification, outils, risques). Le cours ajoute un enchaînement en 5 verbes (collecter, analyser, synthétiser, partager, agir) et des livrables (rapport de REX, bonnes pratiques, plan d'actions). Piste : reprendre ces 5 lignes de pratiques comme grille de la rétro finale, et la remplir à partir des §6 et §9 du livret. Critère : bilan ; réaction face à un imprévu.
3. **Le bilan humain** (diapo 30) : ressenti de chacun, contributions reconnues, compétences acquises, temps d'échange à la fin. Piste : 20 minutes à trois en dernier sprint, une ligne par personne dans le livret. Ne s'applique pas : mobilité, « communauté d'anciens », image employeur.
4. **Critères de clôture et recette** (diapos 25-26) : livrables livrés et acceptés, critères qualité remplis, leçons documentées, archives à jour. Recette fonctionnelle (métier) puis technique (intégration, charge, sécurité, accès), chacune avec un PV, puis Go / No Go. Piste : transformer ces listes en case à cocher pour la dernière Sprint Review, avec la DoD de `pilotage-soutenance.md` ; la recette technique recoupe déjà les tests de charge et de sécurité du POC. Ne s'applique pas : contrats, paiements finaux, libération de ressources.
5. **Passage en run et transition** (diapos 27, 31) : transférer livrables, documentation et accès à l'équipe d'exploitation. `DÉDUIT` : le POC n'a pas d'équipe run ; on pourrait seulement s'en inspirer pour la liste « ce qu'il faudrait léguer » (README, runbook de démo, schémas) à la fin de la soutenance.
6. **Atelier COPIL de clôture** (diapos 32-33) : le plan d'une présentation de clôture : bilan projet, KPI de réussite, risques rencontrés, bilan humain, REX, passage en run, recommandation Go / No Go clôture. `DÉDUIT` : ce plan en 7 points est une trame possible pour la partie « organisation et retour d'expérience » de l'oral. Le cours montre une clôture honnête : un dépassement et un retard y sont écrits à côté des points atteints.

**B. Indicateurs, à la taille de trois personnes**
7. **Peu de KPI, chacun avec un propriétaire** (diapo 5) : définition, cible, périodicité, statut ; 5 à 10 KPI au plus, « un KPI non suivi ne sert à rien ». Piste : 4 à 5 indicateurs tirés de Jira / GitHub (stories terminées par sprint, PR mergées, pipeline verte, risques ouverts, anomalies ouvertes) ; les cibles restent à fixer par l'équipe. Critère : outils, suivi.
8. **Boucle de vie du tableau de bord** (diapos 3, 9) : collecter, mettre à jour, analyser les écarts, présenter, agir, améliorer (PDCA, diapo 4). Piste : la faire tenir dans le Daily / la Sprint Review déjà prévus, sans réunion en plus.
9. **Valeur acquise (CV, SV, CPI, SPI, diapo 6)** : ne s'applique pas telle quelle (pas de budget en euros dans le POC). `DÉDUIT` : seul le SPI a un équivalent possible (stories terminées / stories prévues par sprint), à ne citer que si l'équipe le calcule vraiment. Ne rien chiffrer avant d'avoir les données.
10. **Prioriser les actions** (diapo 12) : noter chaque action selon impact, urgence, facilité et effort (1 à 5). Piste : pour trier les actions de rétro quand elles dépassent ce que trois personnes peuvent faire en un sprint.

**C. Rôles, parties prenantes, communication**
11. **Rôles et RACI** : le cours (Plan de management, diapo 106) demande en atelier l'organigramme et le RACI de l'équipe ; le détail d'un RACI n'est pas dans les diapositives lues. Le rôle du chef de projet (diapo 9) y est surtout juridique : risques juridiques, conformité, DPO / juristes. Piste : un RACI d'une page (qui est Responsable, qui rend des comptes, qui est consulté, informé) pour les métiers du POC (dev par stack, DevOps, sécurité, PO) ; il sert aux §1 et §4 des consignes et complète le tableau des rôles du livret §1, qui n'a pas les interactions.
12. **Parties prenantes** (diapo 67) : registre, matrice pouvoir / intérêt (l'atelier de la diapo 73 dit « Influence / Impact »), plan d'engagement. `DÉDUIT` : pour le POC, la liste tient en quelques lignes (équipe, enseignant-évaluateur / sponsor, jury, futur utilisateur fictif de la franchise).
13. **Plan de communication** (diapos 10, 76) : pour chaque public, quoi, à qui, à quelle fréquence, par quel canal (exemple : point d'avancement hebdomadaire, alerte à l'événement). Piste : un tableau de 4 lignes (Daily, Sprint Review, alerte blocage, point avec l'enseignant) avec les outils déjà en place (Jira, GitHub), pour répondre à « outils collaboratifs ». Ne s'applique pas : COPIL mensuel, newsletter, intranet.

**D. Déjà relevé dans la première version**
14. Contrat de collaboration au départ (cours Agilité, « avant de commencer ») : 30 minutes à trois, notées dans le livret §1, point de départ « avant / après » du bilan.
15. Une analyse de cause sur le pire imprévu (Ishikawa, 5 pourquoi, 5W2H : diapos 20-23, avec atelier sur « l'effet le plus important de votre projet »). Piste : l'utiliser une fois, pour « réaction face à un imprévu ». Les 5 pourquoi sont le plus léger des trois.
16. Lier chaque obstacle O-xx à l'action de rétro et à l'axe A-xx du §9 (aujourd'hui trois tableaux non reliés), pour montrer difficulté, solution et axe d'amélioration comme le demandent les consignes.

Ce que `docs/` ne couvre pas encore : le lien obstacle / rétro / axe (16), un RACI et les interactions (11), un plan de communication (13), un « avant » (14), un plan de clôture et de bilan (1, 2, 4, 6), quelques indicateurs de suivi (7).

## Sources

Cours (relatifs au dossier des cours) :
- `B2_Cours/Management/SUIVI, Clôture et capitalisation des projets.pptx` : diapos 3-6, 9-12 (tableau de bord, KPI, valeur acquise, priorisation), 20-23 (5 pourquoi, Ishikawa, 5W2H), 24-33 (clôture, recette, transition, bilan, REX diapo 29, bilan humain, passage en run, COPIL de clôture), ateliers et 20 QCM.
- `B2_Cours/Management/Plan de Management de projet.pptx` : diapos 9, 67, 73-76, 81-83, 106, 173 (rôle du chef de projet, parties prenantes, communication, ateliers).
- `B1_Cours/Agilité/Initiation Agilité - MAALSI.pptx` : rétrospective (diapo 92), vélocité, burnup, diapos 106 à 108.

Dépôt : `docs/pilotage-soutenance.md` (§2, §5), `docs/livret-scrum.md` (§1, §6, §7, §9, §10). Attendus : consignes du bloc 3 (§1, §4) et grille d'évaluation (`Consigne_Bloc3/`).

## Limites

- Les exemples du cours sont ceux d'un projet ERP de 9 mois et de 500 k€ ; aucune valeur n'en est reprise pour goodfood. La note décrit des méthodes, pas un bilan du projet : aucun retour d'expérience de l'équipe n'y est écrit.
- Les cours ne donnent pas de méthode de REX détaillée au-delà de la diapo 29 ; le cours Agilité date du bloc 1 et décrit la rétro en une ligne.
- Non couverts : le contenu d'un RACI (pas de diapo de cours transcrite, seulement l'atelier), la suite de la diapo 173 (barème du sponsor tronqué), les diapositives 34 et suivantes du cours Suivi (QCM), les autres diapositives du Plan de management, les cours non lus.
- Une diapo du cours (15) a des seuils de criticité incohérents ; elle n'est pas reprise ici.
- Aucune de ces pistes n'est testée sur l'équipe ; la charge (quelques heures au total) est une estimation, non mesurée.
- Les risques sont dans `risk-management.md`.

## Pourra resservir pour

La partie « organisation d'équipe et retour d'expérience » de la soutenance (8 janvier 2027) : critères « organisation du groupe et bilan points forts / axes d'amélioration », « réaction face à un imprévu », « métiers et interactions ». Documents : tenue du livret Scrum (§1, §6, §9, §10), DoD et rétrospectives de `pilotage-soutenance.md`, choix des indicateurs de suivi, contenu de la dernière Sprint Review.
