<!-- docs/plan-realisation.md SS2 : chaque tache Jira doit tracer objectif, responsable, criteres, PR et preuve. -->

## Story Jira

- Cle : `GF-___` (remplacer par une cle existante)
- Lien : https://goodfoodalexisgabriellukas.atlassian.net/browse/GF-___

## Objectif

_Besoin adresse et resultat attendu._

## Changements

-

## Criteres d'acceptation

<!-- Ici, dans la Relecture et dans la DoD plus bas, chaque case porte une marque : [x] prouvé ; barrée avec la raison si sans objet ; [ ] suivi de « après fusion » ou « dans GF-<n> » et de l'endroit où ce sera vérifié ; pour les cases de la relecture et de la revue seulement, [ ] « aucune relecture » si personne n'a relu la PR, tant que les relectures sont suspendues. Règle : docs/pilotage-soutenance.md SS2. -->

- [ ]

## Preuve de validation

_Obligatoire : test, capture ou resultat de pipeline._

## Dependances

- Depend de :
- Bloque :

## Relecture

- [ ] Un membre qui n'a pas écrit le code comprend ce qu'il fait, et pourquoi, sans demander à son auteur (règle d'or de lisibilité, importée par le `CLAUDE.md` de la racine).

## Definition of Done (docs/pilotage-soutenance.md SS2)

- [ ] Code pousse, PR revue (>= 1 review, squash merge)
- [ ] Tests verts en CI (`ci-gate`)
- [ ] Quality Gate Sonar OK
- [ ] Aucun secret detecte (Gitleaks)
- [ ] Aucune vulnerabilite CRITICAL/HIGH non traitee (Trivy)
- [ ] Image Docker construite
- [ ] Probes de sante et metriques presentes (si service)
- [ ] Contrats / doc a jour (OpenAPI / AsyncAPI)
- [ ] Deployable dans Minikube
- [ ] Criteres d'acceptation demontres
