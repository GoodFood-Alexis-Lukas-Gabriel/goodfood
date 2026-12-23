# Le programme de la comparaison. Il se construit dans l'image : seul Docker est nécessaire sur le poste.
FROM maven:3.9-eclipse-temurin-21 AS build
WORKDIR /src

# Les bibliothèques d'abord : cette couche reste en cache tant que le pom.xml ne change pas.
COPY pom.xml ./
RUN mvn --batch-mode --no-transfer-progress dependency:go-offline

COPY src/ src/
RUN mvn --batch-mode --no-transfer-progress package

FROM eclipse-temurin:21-jre-alpine
COPY --from=build /src/target/*.jar /app/broker-comparison.jar
USER 10001:10001
# Le nom du scénario s'ajoute à la fin de cette commande : docker compose run --rm comparison <scénario>.
ENTRYPOINT ["java", "-XX:MaxRAMPercentage=50", "-jar", "/app/broker-comparison.jar"]
