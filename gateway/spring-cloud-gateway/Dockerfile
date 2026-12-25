# Image de la gateway. Contexte de build : ce dossier (gateway/spring-cloud-gateway),
# comme dans .github/workflows/cd.yml.

# --- Build : Maven et JDK 21 -------------------------------------------------------------
FROM maven:3.10.0-eclipse-temurin-27 AS build
WORKDIR /src

# Dépendances seules d'abord : cette couche reste en cache tant que pom.xml ne change pas.
COPY pom.xml ./
RUN mvn -B -q --no-transfer-progress dependency:go-offline

COPY src/main/ src/main/
# Sans les tests : ils lisent le chart de Keycloak, hors de ce dossier. C'est ci.yml qui les lance.
# Le .jar est ensuite rangé en dossiers, du moins changeant au plus changeant : un dossier par couche de l'image.
RUN mvn -B -q --no-transfer-progress -Dmaven.test.skip=true package \
 && cp target/*.jar application.jar \
 && java -Djarmode=tools -jar application.jar extract --layers --destination extracted

# --- Exécution : Java 21 sur Alpine ------------------------------------------------------
# Garder le nom « runtime » : cd.yml refait l'étape de ce nom à chaque build, au lieu de la prendre dans son cache.
FROM eclipse-temurin:21-jre-alpine AS runtime
# Prend les correctifs d'Alpine sortis depuis cette image de base. Sans eux, le scan de la CD peut refuser l'image :
# le 25/12/2026, l'image de base seule avait des failles HIGH déjà corrigées.
RUN apk upgrade --no-cache
WORKDIR /app
COPY --from=build /src/extracted/dependencies/ ./
COPY --from=build /src/extracted/spring-boot-loader/ ./
COPY --from=build /src/extracted/snapshot-dependencies/ ./
COPY --from=build /src/extracted/application/ ./

# 8080 : tout ce qui est public, et les sondes. 8081 : gestion (santé, et métriques lues par Prometheus sur le pod).
EXPOSE 8080 8081

# En nombre : Kubernetes doit pouvoir vérifier que ce n'est pas root (runAsNonRoot).
USER 10001:10001

ENTRYPOINT ["java", "-jar", "application.jar"]
