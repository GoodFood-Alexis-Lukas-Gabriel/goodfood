# L'image de Jenkins, avec les outils que le Jenkinsfile appelle. Les images de départ
# sont figées par leur empreinte (@sha256) : elles sont les mêmes sur tous les postes.

# Le client docker de Jenkins vient de cette image, qui est aussi le second Docker de
# compose.yaml (target: docker-engine).
FROM docker:29.10.2-dind@sha256:2e5afaf0dca61bfd7da2939d4d446772b9fdcd2f9da0d18a4613d4a454dfb30c AS docker-engine

# GitHub Actions lit cette ligne pour lancer la même image (.github/workflows/security.yml) :
# garder sa forme, FROM … AS gitleaks.
FROM ghcr.io/gitleaks/gitleaks:v8.24.3@sha256:e1b35e12a8c6fa8901f060459cfb6b2fc4c484d3afbe3b029733a3bbfab07055 AS gitleaks
# Trivy a la version que son action choisit dans GitHub Actions. Dependabot ne le monte
# donc pas : le changer à la main, avec l'action (dette DL-28 de docs/livret-scrum.md).
FROM aquasec/trivy:0.70.0@sha256:be1190afcb28352bfddc4ddeb71470835d16462af68d310f9f4bca710961a41e AS trivy

FROM jenkins/jenkins:2.580.3-lts-jdk21@sha256:161ec15b027ea80911256552191034bf2aaede1aa39dd06ca1fef60d9b585be5
# Le dossier où compose.yaml monte le dépôt.
ARG REPO_MOUNT

USER root
# jq sert à detect-modules.sh.
RUN apt-get update && apt-get install -y --no-install-recommends jq && rm -rf /var/lib/apt/lists/*
COPY --from=docker-engine /usr/local/bin/docker /usr/local/bin/docker
COPY --from=docker-engine /usr/local/libexec/docker/cli-plugins/docker-buildx /usr/local/libexec/docker/cli-plugins/docker-buildx
COPY --from=gitleaks /usr/bin/gitleaks /usr/local/bin/gitleaks
COPY --from=trivy /usr/local/bin/trivy /usr/local/bin/trivy
# Un outil qui ne démarre pas dans cette image se voit ici, pas au premier build.
RUN gitleaks version && trivy --version && docker --version && docker buildx version
# Le dépôt monté n'appartient pas au compte jenkins : Git refuserait de le lire.
RUN git config --system --add safe.directory "${REPO_MOUNT}"

USER jenkins
COPY plugins.yaml /usr/share/jenkins/ref/plugins.yaml
RUN jenkins-plugin-cli --plugin-file /usr/share/jenkins/ref/plugins.yaml
# Le greffon configuration-as-code cherche sa configuration à cet endroit.
ENV CASC_JENKINS_CONFIG=/usr/share/jenkins/jenkins.yaml
COPY jenkins.yaml ${CASC_JENKINS_CONFIG}
