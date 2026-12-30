# E-mails HTML : affichage, identité et vérification

## Question

23/12/2026, GF-62 : comment écrire un e-mail (« commande reçue », puis « annulée »
et « livrée ») aux couleurs de GoodFood, lisible dans Gmail, Outlook et les
autres messageries, sans image hébergée, et comment le vérifier ? L'envoi
lui-même est dans [la note Mailjet](mailjet-emails.md).

## Réponse

### Mise en page

- **Tableaux** pour la structure (`role="presentation"`, `cellpadding="0"`,
  `cellspacing="0"`, `border="0"`). Le tableau des plats est un vrai tableau,
  avec des `th`. Ni `flex`, ni `grid`, ni `position`.
- **Styles en ligne** pour tout ce qui compte. Un `<style>` ne sert qu'en plus,
  dans `<head>`, sous 16 384 caractères : Gmail l'ignore à l'impression et à
  l'affichage du message entier.
- **Largeur** : `width="100%"` et `max-width:600px`, plus un tableau de 600 px
  réservé à Outlook classique (`<!--[if mso]> … <![endif]-->`), qui n'applique
  `max-width` qu'aux tableaux (`DÉDUIT` pour le tableau de repli, pratique
  courante). Une seule colonne.
- **Espaces** : `padding` sur les `td` seulement (seul endroit sûr sous Outlook
  classique), pas de `margin` pour placer les blocs.
- **Polices** : `Arial, Helvetica, sans-serif`, taille en px, `line-height` en
  px. Les polices web (`@font-face`) ne passent ni dans Gmail ni dans Outlook.
- **Bouton** : un `td` avec `bgcolor`, `padding` et `border-radius`, un lien à
  l'intérieur. Sous Outlook classique il sera carré, et seul le texte sera
  cliquable. C'est acceptable (pas de VML).
- **Coins arrondis** : décor seulement, ignorés par Outlook classique.
- **Taille** : rester sous 102 Ko de HTML, au-delà Gmail coupe le message
  (chiffre de sources tierces ; Google dit seulement « compact »). Notre e-mail
  « commande reçue » en pèse 5 pour deux plats, sans le logo.
- Mettre `lang="fr"`, un `charset`, un `viewport`, un `alt` à l'image.

Outlook a plusieurs moteurs. Seul **Outlook classique pour Windows** utilise
Word. Le nouvel Outlook pour Windows, Outlook.com, Mac et mobile utilisent un
moteur web (`DÉDUIT` pour le nouvel Outlook : sources tierces). Microsoft annonce
le classique pris en charge jusqu'en 2029 au moins, et conseille de proposer le
nouveau par défaut à partir de mars 2027. Il faut donc encore compter avec Word.

### Identité relevée dans les maquettes

| Rôle | Couleur | Source |
|---|---|---|
| Violet du logo mobile | `#6e50ba` | `logo.png` (mesuré) |
| Violet du logo web | `#4f338e` environ | `01-home.png` (mesuré) |
| Violet principal, clair, foncé (mobile) | `#7c5cfc`, `#9b82fc`, `#5a3fd9` | `style.css` |
| Texte, texte secondaire | `#2d3436`, `#636e72` | `style.css` |
| Fond de page, carte, teinte violette | `#f5f6fa`, `#ffffff`, `#f0eeff` | `style.css` |
| Vert, rouge, jaune | `#34c759`, `#c7384f`, `#ffb800` | `style.css` |

- **Polices** : Poppins (titres) et Nunito (texte) sur mobile. Celle des images
  web n'est pas identifiée. Dans l'e-mail : Arial.
- **Formes** : cartes blanches arrondies (12 à 24 px, 16 px le plus souvent),
  ombre violette légère ; boutons violets pleins, arrondis (16 px), texte blanc
  en gras ; étiquettes en pastille. Ne pas compter sur l'ombre dans l'e-mail.
- **Logo** : feuilles et « GOOD FOOD ». Fichier du mobile : PNG 555 × 272, fond
  transparent, 230 Ko. Celui de l'e-mail : 320 × 123 pour un affichage à 160 px,
  sur un fond blanc opaque, 9,8 Ko.

Contrastes (formule WCAG 2.2 ; 4,5 pour un texte normal, 3 pour un grand) :

| Texte sur fond | Rapport | Verdict |
|---|---|---|
| `#2d3436` sur blanc, sur `#f5f6fa`, sur `#f0eeff` | 12,7 ; 11,7 ; 11,1 | bon |
| `#636e72` sur blanc, sur `#f5f6fa`, sur `#f0eeff` | 5,2 ; 4,9 ; 4,6 | bon |
| blanc sur `#5a3fd9` (bouton) | 6,7 | bon |
| `#5a3fd9` sur blanc, sur `#f0eeff` | 6,7 ; 5,8 | bon |
| `#6e50ba` sur blanc ; blanc sur `#6e50ba` | 6,0 | bon |
| `#c7384f` sur blanc | 5,1 | bon |
| blanc sur `#7c5cfc`, ou `#7c5cfc` sur blanc | 4,4 | **insuffisant** pour un texte normal |
| `#b2bec3` sur blanc ; blanc sur `#34c759` | 1,9 ; 2,2 | **à éviter** |

**Proposition** : boutons et liens en `#5a3fd9`, pas en `#7c5cfc`.

### Le logo sans adresse publique

| Piste | Gmail | Outlook | À savoir |
|---|---|---|---|
| Image jointe `cid:` | affichée (à confirmer à l'essai) | idem | environ 6 Ko de plus par message |
| `data:` base64 | **non** (web, Android, iOS) | oui ; partiel sous Windows (pas les GIF) | à écarter |
| SVG dans le HTML | **non** | **non** | à écarter |
| Texte mis en forme | oui | oui | rien à joindre, pas le vrai logo |

**Proposition** : `cid:`, avec un `alt="GoodFood"` mis en forme (violet, gras)
qui sert de repli. En v3.1, la propriété est `InlinedAttachments`
(`ContentType`, `Filename`, `ContentID`, `Base64Content`), et le HTML cite
`cid:<ContentID>`. Pièces jointes comprises : moins de 15 Mo. Avec le SDK
6.2.0 : `com.mailjet.client.transactional.Attachment` (champ `contentID`), passé
à `TransactionalEmail.builder().inlinedAttachment(…)` (essayé contre un faux
serveur ; Mailpit montre bien le logo dans l'e-mail, pas en pièce jointe).
Certaines messageries montrent en plus un trombone.

L'effet d'une image jointe sur le classement en indésirables est `INCONNU`
(cherché, aucune source fiable).

### Mode sombre

| Messagerie | Ce qu'elle fait d'un e-mail clair |
|---|---|
| Gmail web | rien : le message reste clair |
| Gmail Android et iOS | assombrit les fonds clairs, éclaircit le texte foncé |
| Outlook (web, nouveau, mobile) | recolore en partie ; un bouton rend le clair |
| Outlook classique, thème noir | recolore, sans moyen de l'empêcher (source tierce) |
| Apple Mail | ne recolore pas un message qui fixe ses couleurs (source tierce) |

**Le plus simple** : un seul thème, clair, sans CSS de mode sombre.

- Ajouter `<meta name="color-scheme" content="light only">` (et
  `supported-color-schemes`) : Google dit que ses applications gardent alors le
  clair, pour les comptes Google.
- Donner une couleur de fond **et** de texte à chaque bloc.
- Le violet du logo, sur fond transparent, risque de disparaître sur un fond
  foncé : le PNG de l'e-mail a un fond blanc opaque.

### Version texte

**Pas écrite pour l'instant** : à ajouter si les e-mails arrivent en
indésirables. Ce serait un second gabarit `order-received.txt` (mode `TEXT` de
Thymeleaf), avec les mêmes lignes et le total ; Mailjet ne la fabrique pas. Elle
sert aux lecteurs qui n'affichent pas le HTML (`DÉDUIT` pour l'accessibilité) et
évite la règle `MIME_HTML_ONLY` de SpamAssassin, au poids faible (0,1).

### Vérifier sans envoyer : Mailpit

Mailpit **1.35.1** (13/12/2026), licence MIT, image
`docker.io/axllent/mailpit:v1.35.1`, essayé avec 256 Mo.

1. `POST /api/v1/send` (sans SMTP) : `From`, `To`, `Subject`, `HTML`, `Text`,
   `Attachments` (`Content` en base64, `Filename`, `ContentID`, `ContentType`).
   Une pièce avec `ContentID` sort bien en `multipart/related`, `inline`.
2. `GET /api/v1/message/{ID}/html-check` : `Total` (pourcentages) et `Warnings`,
   chacun avec `Slug`, `Score` et `Results` (messagerie, plateforme, version,
   `yes`, `partial` ou `no`).
3. L'aperçu se regarde sur `http://localhost:8025`.

Données : caniemail.com, embarquées (mise à jour du 16/09/2026, 308 critères) :
Gmail, Outlook, Apple Mail, Yahoo, Orange, SFR, Free, La Poste, Samsung,
Thunderbird, Proton et d'autres. Aucun appel extérieur pour ce contrôle, sauf les
feuilles et polices distantes (`--block-remote-css-and-fonts`).

**Dans un test automatique : oui** (API JSON). Mais **ne pas juger sur le score** :
à l'essai, un bon exemple a eu 95,9 % et le même avec `flex`, `data:` et SVG
94,8 %. Comparer la **liste des `Slug`** à une liste acceptée : le bon exemple en
donnait 12, tous des défauts connus et tolérés ; le mauvais ajoutait `css-gap`,
`html-svg`, `css-box-shadow`, `css-display-flex`, `html-style`, `image-base64`
(et `css-height`). `Results` mêle les vieilles versions (Outlook 2007) aux
récentes.

**La liste de nos e-mails**, la même pour « commande reçue » (23/12/2026), « annulée »
et « livrée » (28/12/2026), a 11 critères, tous tolérés : `css-background-color`,
`css-border`, `css-border-radius`, `css-display`, `css-font-weight`,
`css-line-height`, `css-margin`, `css-max-width`, `css-padding`, `css-width`,
`html-body`. Les plus mal suivis sont le style de `<body>` (39 % des messageries ;
le tableau du dessous porte la même couleur de fond), `display:block` sur le logo
(57 %) et les coins arrondis (64 %, un décor). Un critère de plus dans cette
liste est à regarder.

**Retenu** : le test ordinaire vérifie le texte produit par Thymeleaf, sans
réseau ; le contrôle Mailpit se lance à la main, quand le gabarit change
(README de `services/notification-service`). Ce contrôle lit une table de
compatibilité : **ce n'est pas un rendu**.

### Vérifier pour de vrai, à la fin

Envoyer une commande avec un nom long, des accents, `€` et plusieurs lignes.

| Où | Ce qu'on y voit |
|---|---|
| Gmail dans un navigateur | logo, largeur, expéditeur, dossier (indésirables ?) |
| Gmail sur Android, clair puis sombre | recoloration, logo, largeur au téléphone |
| Outlook.com dans un navigateur, clair puis sombre | vaut aussi pour le nouvel Outlook (`DÉDUIT`) |
| Outlook classique sur Windows, si un poste l'a | largeur, espaces, bouton, moteur Word |
| Apple Mail sur iPhone, si un membre en a un | moteur d'Apple, mode sombre |

Partout : logo affiché (ou son `alt`), pas de trombone gênant, alignement des
prix, contraste, lien du bouton, message non coupé.

## Sources

Lues le 23/12/2026.

- Gmail, CSS (page du 24/11/2026) : `<style>`, limite, mode sombre,
  `light only` : <https://developers.google.com/workspace/gmail/design/css>
- Microsoft, étapes vers le nouvel Outlook (page du 04/12/2026) :
  <https://learn.microsoft.com/en-us/microsoft-365-apps/outlook/get-started/guide-product-availability> ;
  mode sombre :
  <https://support.microsoft.com/en-US/Outlook/dark-mode-in-outlook-com-and-outlook-on-the-web>
- Compatibilité : <https://www.caniemail.com/api/data.json> (mise à jour du
  16/09/2026 ; plusieurs essais datent de 2019 à 2024).
- Mode sombre, source tierce :
  <https://www.courier.com/blog/dark-mode-email-design> (21/08/2026).
- Coupure de Gmail, source tierce :
  <https://knowledge.hubspot.com/marketing-email/review-and-decrease-the-size-of-marketing-emails>
- Mailjet :
  <https://dev.mailjet.com/docs/email-api/send-api-v31/send-attached-files> ;
  sources de `mailjet-client` 6.2.0 (Maven Central).
- Mailpit : <https://mailpit.axllent.org/docs/usage/html-check/> ; code à
  l'étiquette `v1.35.1` ; `/api/v1/swagger.json` d'un conteneur lancé.
- SpamAssassin : `rules/50_scores.cf`, branche `trunk` de
  <https://github.com/apache/spamassassin>.
- WCAG 2.2, 1.4.3 :
  <https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html>

## Limites

- Aucun e-mail envoyé à une vraie messagerie : l'affichage, le `cid:`, le mode
  sombre et le classement en indésirables ne sont pas vérifiés.
- L'ajout du suivi des ouvertures et des clics par Mailjet (réécriture des
  liens) n'a pas été regardé.
- Mailpit n'a pas été essayé depuis un test Java ni dans la CI.

## Pourra resservir pour

GF-62, GF-63, GF-100 (e-mails « annulée » et « livrée »), GF-56 et GF-57
(couleurs et contrastes du web).
