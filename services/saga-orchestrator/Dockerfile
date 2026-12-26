# Image de la Saga. Contexte de build : ce dossier (services/saga-orchestrator),
# comme dans .github/workflows/cd.yml. Même construction que Catalog et Order.

# --- Build : SDK .NET 10 (la version exacte suit global.json) ---------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restauration seule d'abord : cette couche reste en cache tant que les dépendances ne changent pas.
COPY global.json ./
COPY src/SagaOrchestrator/SagaOrchestrator.csproj src/SagaOrchestrator/
RUN dotnet restore src/SagaOrchestrator/SagaOrchestrator.csproj

COPY src/ src/
RUN dotnet publish src/SagaOrchestrator/SagaOrchestrator.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# --- Exécution : runtime ASP.NET « chiseled » ---------------------------------------------
# Image minimale, sans shell ni gestionnaire de paquets. Le tag 10.0 suit les correctifs de
# sécurité : il doit fournir le runtime 10.0.16 ou plus (CVE-2026-128145).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS runtime
WORKDIR /app
COPY --from=build /app ./

# La Saga n'a pas d'API. 8080 : sondes de santé (kubelet). 8081 : gestion (/metrics, lu par Prometheus sur le pod).
ENV ASPNETCORE_HTTP_PORTS=8080;8081
EXPOSE 8080 8081

# Utilisateur non-root fourni par l'image.
USER $APP_UID

# « migrate » en argument lance les migrations puis s'arrête (Job Helm).
ENTRYPOINT ["dotnet", "SagaOrchestrator.dll"]
