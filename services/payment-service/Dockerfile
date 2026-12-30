# Image de Payment Service. Contexte de build : ce dossier, comme dans .github/workflows/cd.yml.

# À garder égale à la version d'uv de .github/workflows/ci.yml.
FROM ghcr.io/astral-sh/uv:0.12.15 AS uv

# --- Build : dépendances figées par uv.lock ----------------------------------------------
FROM python:3.13-slim AS build
COPY --from=uv /uv /bin/uv
ENV UV_COMPILE_BYTECODE=1 UV_LINK_MODE=copy UV_PYTHON_DOWNLOADS=never
WORKDIR /app

# Dépendances seules d'abord : cette couche reste en cache tant qu'elles ne changent pas.
COPY pyproject.toml uv.lock .python-version ./
# --no-build : aucun script d'installation d'une dépendance n'est exécuté.
RUN uv sync --locked --no-dev --no-cache --no-build

COPY src/ src/
# Compilé ici : à l'exécution, le système de fichiers est en lecture seule.
RUN python -m compileall -q src

# --- Exécution ---------------------------------------------------------------------------
FROM python:3.13-slim
# Le service n'installe rien : sans pip, l'image n'a plus les bibliothèques qu'il embarque, ni leurs failles.
RUN python -m pip uninstall --yes --root-user-action=ignore pip
WORKDIR /app
COPY --from=build /app ./

ENV PATH="/app/.venv/bin:$PATH" PYTHONUNBUFFERED=1 BIND_ADDRESS=0.0.0.0
# 8080 : webhooks et sondes. 8081 : gestion (/metrics, lu par Prometheus sur le pod).
EXPOSE 8080 8081

# En nombre : Kubernetes doit pouvoir vérifier que ce n'est pas root (runAsNonRoot).
USER 10001

# « migrate » en argument lance les migrations puis s'arrête (Job Helm).
ENTRYPOINT ["python", "src/manage.py"]
CMD ["run_service"]
