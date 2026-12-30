# Droits des membres de l'organisation GitHub et rôles sur le dépôt

## Question

20/12/2026. Que peuvent faire Alexis, Lukas et Gabriel sur l'organisation `GoodFood-Alexis-Lukas-Gabriel` et sur le dépôt `goodfood`, et faut-il restreindre ces droits ? Question posée dans le guide des réglages GitHub (partie organisation), demandé le 20/12 pour « sécuriser au maximum » le dépôt.

## Réponse

- **Les rôles** (API, 20/12/2026) : Alexis (`AlexisMettendorff`) et Gabriel (`Kizz4`) sont propriétaires de l'organisation ; Lukas (`sogluk76`) est simple membre. Tous les trois sont `admin` du dépôt. Il n'y a ni collaborateur extérieur, ni équipe, ni invitation en attente.
- **Les droits des membres** (API) : un membre peut supprimer ou transférer un dépôt dont il est admin (`members_can_delete_repositories: true`), changer sa visibilité (`members_can_change_repo_visibility: true`), créer des dépôts publics ou privés (`members_can_create_repositories: true`), et, comme admin d'un dépôt, y inviter des collaborateurs extérieurs (`members_can_invite_outside_collaborators: true`). Avant les changements du 20/12 (voir « Appliqué le 20/12/2026 »), la permission de base valait `read` et la 2FA n'était pas exigée (`two_factor_requirement_enabled: false`), mais aucun membre n'était sans 2FA.
- **Le rôle `admin` d'un dépôt**, d'après la doc GitHub, permet de supprimer, transférer ou rendre public le dépôt (si les réglages de l'organisation le permettent), de changer ses réglages, de gérer les accès, les collaborateurs extérieurs, les webhooks, les clés de déploiement et les secrets Actions. Le rôle `maintain` garde le push, la fusion des PR et les réglages de fusion, mais pas le reste. Les secrets Actions restent gérables par l'API dès le rôle `write`.
- **Ce qui se rattrape** : un propriétaire peut restaurer certains dépôts supprimés. Un dépôt rendu public, lui, a pu être lu et copié entre-temps.
- **Les limites de l'offre Free** (doc GitHub) : seule l'offre Enterprise Cloud permet d'empêcher les admins d'un dépôt d'inviter des collaborateurs extérieurs, ou de limiter la création aux dépôts privés. Sur l'offre Free, on peut réserver aux propriétaires la suppression, le transfert et le changement de visibilité, et autoriser ou interdire la création de dépôts.
- **Sans effet sur l'accès de l'équipe** (vérifié le 20/12) : exiger la 2FA, puisque aucun membre n'est sans 2FA ; passer la permission de base à « No permission », puisque les trois ont un rôle direct sur le dépôt, qui passe avant la permission de base, et que le dépôt n'a aucun fork.
- **Appliqué le 20/12/2026** par Gabriel, dans l'interface : 2FA exigée et permission de base « No permission ». Relu avec l'API le même jour à 16:17 : `two_factor_requirement_enabled: true`, `default_repository_permission: none` ; les trois membres sont toujours là, aucun n'est sans 2FA, et tous gardent le rôle `admin` sur le dépôt.
- **Retenu le 20/12/2026** (« 1 ») : les droits de Lukas restent tels quels. Options écartées : réserver aux propriétaires la suppression, le transfert, le changement de visibilité et la création de dépôts ; en plus, passer Lukas en `maintain` ; faire de Lukas un propriétaire. Limite acceptée : depuis le compte de Lukas, une fausse manœuvre ou une session volée peut rendre le dépôt public, le supprimer ou y inviter un compte extérieur.
- **Dépôt public depuis le 25/12/2026.** Demande de Gabriel : les trois membres contribuent, toute autre personne ne fait que lire.
  - Déjà en place (API) : trois collaborateurs, tous `admin` ; ni invitation, ni clé de déploiement, ni webhook ; `pull_request_creation_policy: collaborators_only` ; signalement privé de failles coupé ; aucun workflow lancé par `pull_request_target`, `issue_comment` ou `workflow_run`.
  - Réglé le 25/12 (API) : interactions réservées aux collaborateurs (issues, commentaires, PR) jusqu'au 25/06/2027, la durée la plus longue que GitHub accepte ; accord d'un membre avant tout contrôle lancé par une PR d'une personne extérieure (`approval_policy: all_external_contributors`, avant `first_time_contributors`).
  - Ce qu'on ne peut pas empêcher : lire et copier le dépôt, son historique et les journaux d'Actions.
  - Contrôlé le même jour : Gitleaks 8.24.3 ne trouve aucun secret dans les 239 commits de toutes les branches et PR ; les images GHCR refusent un inconnu (`403`).

## Sources

- API GitHub, relue et changée le 25/12/2026 : `repos/…/interaction-limits`, `repos/…/actions/permissions/fork-pr-contributor-approval`, `repos/…/private-vulnerability-reporting`, `repos/…/collaborators`. Schéma des valeurs possibles : dépôt `github/rest-api-description`.
- Doc GitHub, lue dans sa source le 25/12/2026 : `setting-repository-visibility.md` (« Anyone can fork your repository », « Actions history and logs will be visible to everyone »), `disabling-pull-requests.md` (« Collaborators only »), `limiting-interactions-in-your-repository.md`.

- API GitHub, lue avec `gh api` le 20/12/2026 : `orgs/…/members` (avec `role=admin`, et `filter=2fa_disabled`, qui rend une liste vide) ; `orgs/…/memberships/Kizz4` (`admin`) ; `orgs/…/outside_collaborators`, `orgs/…/teams` et `orgs/…/invitations` (vides) ; `repos/…/collaborators` (trois `admin`) ; `orgs/…` (réglages des membres, `plan.name: free`) ; `repos/…` (`forks_count: 0`). Relus le même jour à 16:17, après les changements.
- Doc GitHub, lue dans sa source (dépôt `github/docs`) le 20/12/2026 :
  - `data/tables/repository-roles.yml` (tableau des rôles) : `admin` seul pour « Delete or transfer repositories out of the organization », « Change a repository's visibility », « Change a repository's settings », « Manage team and collaborator access to the repository », « Manage webhooks and deploy keys » ; `write`, `maintain` et `admin` pour « Create, update, and delete … secrets … using the REST API » ; `maintain` et `admin` pour « Configure pull request merges ».
  - `content/organizations/managing-organization-settings/setting-permissions-for-deleting-or-transferring-repositories.md` : la case « Allow members to delete or transfer repositories for this organization ».
  - `content/organizations/managing-organization-settings/restricting-repository-visibility-changes-in-your-organization.md` : « You can restrict the ability to change repository visibility to organization owners only, or you can allow anyone with admin access to a repository to change visibility ».
  - `content/organizations/managing-organization-settings/setting-permissions-for-adding-outside-collaborators.md` : « By default, anyone with admin access to a repository can invite outside collaborators to work on the repository » ; « Only organizations that use … Enterprise Cloud can restrict the ability to invite outside collaborators to organization owners ».
  - `content/organizations/managing-organization-settings/restricting-repository-creation-in-your-organization.md` : « Organizations using … Enterprise Cloud can also restrict members to creating private repositories only ».
  - `content/repositories/creating-and-managing-repositories/restoring-a-deleted-repository.md` : « Organization owners can restore deleted repositories that were owned by the organization ».
  - `content/organizations/managing-user-access-to-your-organizations-repositories/managing-repository-roles/setting-base-permissions-for-an-organization.md` : « If someone with admin access to an organization's repository grants a member a higher level of access for the repository, the higher level of access overrides the base permission ».
  - `content/organizations/keeping-your-organization-secure/managing-two-factor-authentication-for-your-organization/requiring-two-factor-authentication-in-your-organization.md` : la case « Require two-factor authentication for everyone in your organization », sous Settings → Authentication security ; les collaborateurs extérieurs sans 2FA sont retirés de l'organisation.

## Limites

- Que `sogluk76` soit Lukas est DÉDUIT : son profil n'a pas de nom, et c'est le seul membre qui n'est ni Alexis ni Gabriel.
- Le jeton `gh` du poste n'a pas le droit `admin:org` : les réglages de l'organisation se changent dans l'interface, par un propriétaire.
- Le tableau des rôles a été lu dans la source de la doc, pas essayé sur le dépôt.
- Ce qui arrive à un membre qui désactive sa 2FA une fois la règle en place n'a pas été lu : la page parle des collaborateurs extérieurs.

## Pourra resservir pour

- Le guide des réglages GitHub (partie organisation), et l'arrivée ou le départ d'un membre.
- La soutenance : qui a quels droits sur le dépôt, et pourquoi.
