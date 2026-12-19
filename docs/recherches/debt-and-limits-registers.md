# Registres de dette technique et de limites acceptées

## Question

Date : 2026-12-13. L'équipe veut un document où noter ses dettes techniques connues (exemple : une même liste de noms de fichiers écrite à deux endroits parce qu'un outil ne lit pas l'autre) et ses limites acceptées (exemple : un outil de hooks pas essayé sous Windows). Existe-t-il des référentiels reconnus qui définissent un tel registre (nom, champs, moment de mise à jour), et en quoi diffère-t-il d'un registre des risques ?

Pourquoi : `.claude/rules/single-source-of-truth.md` demande de noter une dette de valeur dupliquée comme « tâche remise à plus tard » ; les limites acceptées sont aujourd'hui dispersées dans le suivi local. Critères touchés : « bilan faisant apparaître les points forts et les axes d'amélioration » et amélioration continue (voir `lessons-learned.md`, `risk-management.md`).

## Réponse (pistes, aucune n'est une décision)

Il n'existe pas de norme unique qui définisse un « registre de dette ». Il y a quatre familles de référentiels, qui se recoupent.

### Ce qui distingue un registre de risques

- Risque : événement futur incertain, avec probabilité et impact (cours PMP, QCM diapos 155-156 ; `risk-management.md`). Un risque qui arrive devient un problème (issue) : source secondaire, [projectengineer.net](https://www.projectengineer.net/the-pmboks-project-management-documents/) et le cours (« un incident déjà arrivé sort du registre », `risk-management.md`).
- Dette technique : un compromis déjà pris dans le code, l'architecture ou l'outillage, dont le coût est déjà là et augmente avec le temps. Il n'y a pas de probabilité : la question est « combien ça coûte tant qu'on ne la rembourse pas, et quand la rembourser ». `DÉDUIT` de la définition des consequences du registre SEI (ci-dessous) et de la métaphore ; aucune source lue ne l'écrit en une phrase.
- Limite acceptée : un manque connu, décidé et assumé (contrainte ou hypothèse non vérifiée). Elle n'a pas de coût qui monte ; elle se vérifie ou elle tombe. `DÉDUIT` de la définition de l'assumption log (ci-dessous).

### 1. PMBOK (PMI) : plusieurs journaux, aucun pour la dette

Source : liste d'artefacts PMBOK 7 §4.6.2 décrite par [projectengineer.net](https://www.projectengineer.net/the-pmboks-project-management-documents/) (source secondaire ; le texte PMI payant n'a pas été lu).

| Registre | Définition citée par la source | Champs cités |
|---|---|---|
| Journal des hypothèses (assumption log) | « A document where all project assumptions are recorded, tracked, and managed » | validité de chaque hypothèse, impact si elle est fausse, méthode de validation |
| Journal des problèmes (issue log) | « Tracks and manages problems or obstacles encountered during a project » | description, impact, responsable, statut, actions de résolution |
| Registre des leçons apprises | « Captures insights, successes, and challenges from a project » | ce qui a marché, ce qui n'a pas marché, recommandations |
| Registre des risques | liste des risques les plus importants | probabilité, impact, priorité, plans de réponse |

- Les hypothèses et les contraintes sont consignées ensemble dans le même journal (plusieurs sources secondaires de la recherche web le disent ; aucun « constraint log » séparé trouvé). Un journal des problèmes s'appelle parfois « impediment log » en agile (même source secondaire) : c'est le registre des obstacles O-xx du livret.
- Mise à jour : le registre des leçons apprises est créé tôt et mis à jour en continu jusqu'à la clôture (source secondaire, résultats de recherche, non confirmé par le texte PMI). Pour les autres : `NON VÉRIFIÉ`.
- Limite : le PMBOK n'a pas de registre de dette technique ; une « limite acceptée » correspond au journal des hypothèses et contraintes ; une dette déjà là se rapproche d'un problème (issue) à long terme. `DÉDUIT`.
- Cours : le cours PMP (« Plan de Management de projet », diapo 44) a un titre « Identification des enjeux et contraintes » (triangle d'or, carré d'or, diapos 28-30 du PDF « Project Management J1 ») : seulement des contraintes de projet (coût, délai, périmètre). Aucun journal des hypothèses, des problèmes ni dette technique dans le texte des diapos lues du PMP et du support Suivi ; les diapos sont surtout des images (voir limites). Le cours donne le registre des risques et le REX (`risk-management.md`, `lessons-learned.md`).

### 2. arc42, section 11 « Risques et dette technique »

Source : [docs.arc42.org/section-11](https://docs.arc42.org/section-11/).
- Contenu : « List of risks and/or technical debts, probably including suggested measures », classés par priorité ; les mesures visent à réduire ou éviter un risque, ou à réduire la dette. Destinataires : chefs de projet et product owners.
- Champs : aucun imposé. Moment de mise à jour : non précisé. Distinction risque / dette : non définie par la page, qui les range dans la même liste.
- Pour nous : c'est le format le plus léger (une liste, une mesure par ligne), et le seul qui met dette et risque dans le même document.

### 3. SEI (Kruchten, Nord, Ozkaya) : le registre de dette

Sources : [Managing Technical Debt, extrait InformIT](https://www.informit.com/articles/article.aspx?p=3128836&seqNum=4) ; [fiche SEI « Identify Technical Debt Items »](https://www.sei.cmu.edu/library/managing-technical-debt-identify-technical-debt-items/) ; livre *Managing Technical Debt: Reducing Friction in Software Development* (2019).
- Nom : technical debt registry (inventaire de la dette). Les auteurs le recommandent comme « a key artifact for managing the architecture of a system » (InformIT).
- Champs cités dans l'extrait : les conséquences si on ne la traite pas (à dire en termes métier) et l'approche de remboursement (remediation). L'extrait ne donne pas d'autres champs. `INCONNU` : la liste complète du livre (le chapitre n'a pas été lu).
- Forme : à gérer « in a similar manner to the architectural decision backlog » ; il peut se voir à part mais « does not need to be managed as a separate item » : on peut étiqueter des éléments du backlog produit comme dette (InformIT).
- La fiche SEI dit de construire un inventaire de la dette et d'en consigner les conséquences, pour évaluer l'évolution de l'impact, estimer le coût sur la durée et planifier le traitement. Fréquence de mise à jour : non précisée par les deux pages.
- Distinction avec un risque : la dette est déjà dans le système, son coût se mesure en conséquences ; un risque est un événement possible. `DÉDUIT`.

### 4. Autres références trouvées

- **Quadrant de la dette de Fowler** ([martinfowler.com](https://martinfowler.com/bliki/TechnicalDebtQuadrant.html)) : deux axes, délibérée ou involontaire, prudente ou imprudente. Utile pour une colonne « origine » : une dette « prudent-deliberate » est la dette qu'on prend en le sachant, pour livrer plus tôt (cas des noms de fichiers de secrets dupliqués). Ce n'est pas un registre.
- **ADR, Architecture Decision Records** ([Nygard, 2011](https://www.cognitect.com/blog/2011/11/15/documenting-architecture-decisions) ; [adr.github.io](https://adr.github.io/)) : Titre, Contexte, Décision, Statut (proposed, accepted, deprecated, superseded), Conséquences : « All consequences should be listed here, not just the "positive" ones ». Une limite acceptée (« pas essayé sous Windows ») est exactement une conséquence négative d'une décision. Le dépôt a déjà un journal de décisions D-xx (`livret-scrum.md` §5) et `docs/consignes-et-decisions.md`.

### Comparaison avec les registres du dépôt (observé)

- `docs/livret-scrum.md` §6 obstacles O-xx : date, description, impact, responsable, action, date de résolution (vide aujourd'hui). §7 risques R-xx : probabilité, impact, responsable, mesure préventive, plan de secours, statut. §8 : limites du démonstrateur écrites en une phrase sous le tableau de périmètre. §9 axes A-xx. §5 décisions D-xx.
- Aucun endroit ne porte une dette déjà présente (ex. les noms de fichiers de secrets écrits dans `.gitignore` et `.claude/settings.json`) ni une limite acceptée côté outillage.

### Pistes pour goodfood

- **A. Une section « Dettes et limites acceptées » dans `livret-scrum.md`** (par exemple §8 bis), tableau à colonnes empruntées : n°, description, type (dette ou limite), origine (délibérée prudente, etc., Fowler), conséquence si on ne fait rien (SEI), remboursement ou vérification à faire (SEI, assumption log), décidé le et par qui (ADR), statut. Raison : même format de tableau que O-xx, R-xx, et le livret est déjà la pièce de soutenance. `DÉDUIT`.
- **B. Un fichier à part** (`docs/dette-technique.md`). Plus simple à lire, mais ajoute un document à tenir ; arc42 et SEI disent qu'il n'a pas besoin d'être séparé.
- **C. Tickets Jira avec un label** « dette » ou « limite », comme le préconise SEI (éléments du backlog étiquetés) ; le tableau du livret n'a alors qu'à renvoyer vers les clés `GF-`. À rapprocher de `.claude/rules/github-and-jira.md` (« tâche remise à plus tard » = ticket).
- Mise à jour : à chaque Rétrospective ou Sprint Review, avec le registre des risques (cours : revue à chaque comité et jalon, `risk-management.md`). Une limite acceptée est relue quand on prépare la soutenance (bilan, axes d'amélioration).

## Sources

- arc42, section 11 : https://docs.arc42.org/section-11/
- PMBOK 7 : https://www.projectengineer.net/the-pmboks-project-management-documents/ (secondaire)
- SEI / Addison-Wesley : https://www.informit.com/articles/article.aspx?p=3128836&seqNum=4 ; https://www.sei.cmu.edu/library/managing-technical-debt-identify-technical-debt-items/ ; https://www.sei.cmu.edu/library/architectural-technical-debt-library/
- Fowler : https://martinfowler.com/bliki/TechnicalDebtQuadrant.html
- Nygard (ADR) : https://www.cognitect.com/blog/2011/11/15/documenting-architecture-decisions ; https://adr.github.io/
- Cours PMP (« Plan de Management de projet », diapos 44, 155-156) et PDF « Project Management J1 » (diapos 27-30). Dépôt : `docs/livret-scrum.md` §5 à §9, `docs/pilotage-soutenance.md` §4, `risk-management.md`, `lessons-learned.md`.

## Limites

- Le texte du PMBOK (PMI) n'a pas été lu, seulement un site secondaire : relire la définition avant de la citer en soutenance. Le glossaire PMI n'a pas été consulté.
- Le contenu du livre de Kruchten, Nord et Ozkaya n'est connu que par un extrait ; la liste complète des champs d'un élément du registre est `INCONNU`. Les articles de Kruchten sur la métaphore et le SQALE n'ont pas été cherchés.
- Les diapos du cours étant surtout des images, la recherche de mots (« hypothèse », « dette ») ne couvre que le texte extrait : un passage dans une image a pu échapper. Le dossier `B3_Cours` et les cours de B1 n'ont pas été lus en détail (une recherche de « dette technique » dans le dossier B1 ne renvoie rien).
- Les définitions « dette = déjà là, sans probabilité » et « limite = hypothèse assumée » sont des déductions, pas des citations.

## Pourra resservir pour

Le bilan et les axes d'amélioration de la soutenance (8 janvier 2027), la tenue du livret Scrum (§6 à §9), la règle `single-source-of-truth.md` (dettes à noter), la création des tickets Jira de dette ; en complément de `risk-management.md` et `lessons-learned.md`.
