# Image du site client. Contexte de build : ce dossier, comme dans .github/workflows/cd.yml, plus un
# contexte nommé « apis », le dossier des contrats : le site y lit la forme d'une adresse.
# À la main, depuis la racine du dépôt : docker build --build-context apis=apis apps/customer-web

# --- Build : Node ------------------------------------------------------------------------
# À garder égale à la version de .nvmrc.
FROM node:22-alpine AS build
# Même place que dans le dépôt : le code cherche apis/ à la racine, deux dossiers au-dessus du sien.
WORKDIR /src/apps/customer-web

# Dépendances seules d'abord : cette couche reste en cache tant qu'elles ne changent pas.
COPY package.json package-lock.json ./
# --ignore-scripts : aucun script d'installation d'une dépendance n'est exécuté.
RUN npm ci --ignore-scripts --no-audit --no-fund

COPY --from=apis events/address.v1.schema.json /src/apis/events/
COPY index.html vite.config.ts tsconfig*.json ./
COPY public/ public/
COPY src/ src/
RUN npm run build

# --- Exécution : nginx sur Alpine --------------------------------------------------------
# Garder le nom « runtime » : cd.yml refait l'étape de ce nom à chaque build, au lieu de la prendre dans son cache.
FROM nginx:1.30-alpine-slim AS runtime
# Prend les correctifs d'Alpine sortis depuis cette image de base. Sans eux, le scan de la CD peut refuser l'image.
RUN apk upgrade --no-cache
COPY nginx.conf /etc/nginx/nginx.conf
COPY --from=build /src/apps/customer-web/dist/ /srv/site/

# Le site et la sonde. Seule la gateway l'appelle.
EXPOSE 8080

# En nombre : Kubernetes doit pouvoir vérifier que ce n'est pas root (runAsNonRoot).
USER 10001:10001

# Sans les scripts de démarrage de l'image de base, qui écrivent dans /etc/nginx : ici, tout est en lecture seule sauf /tmp.
ENTRYPOINT ["nginx"]
