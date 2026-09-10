<!-- Modif_Archi SS11 : chaque tache Jira doit tracer objectif, responsable, criteres, PR et preuve. -->

## Story Jira

- Cle : `SCRUM-___` (remplacer par une cle existante)
- Lien : https://goodfoodalexisgabriellukas.atlassian.net/browse/SCRUM-___

## Objectif

_Besoin adresse et resultat attendu._

## Changements

-

## Criteres d'acceptation

- [ ]

## Preuve de validation

_Obligatoire : test, capture ou resultat de pipeline._

## Dependances

- Depend de :
- Bloque :

## Definition of Done (Modif_Archi SS11.13)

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
