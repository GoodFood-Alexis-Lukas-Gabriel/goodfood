{{/* Nom complet des ressources : <release>-catalog-service, ou catalog-service si la release s'appelle ainsi. */}}
{{- define "catalog-service.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name .Chart.Name | trunc 63 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{- define "catalog-service.baseLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{/* Pods de l'API, ceux que le Service sert. « component » écarte le pod du Job de migration. */}}
{{- define "catalog-service.selectorLabels" -}}
{{ include "catalog-service.baseLabels" . }}
app.kubernetes.io/component: api
{{- end -}}

{{- define "catalog-service.labels" -}}
{{ include "catalog-service.baseLabels" . }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
app.kubernetes.io/part-of: goodfood
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{- define "catalog-service.image" -}}
{{ .Values.image.repository }}:{{ .Values.image.tag }}
{{- end -}}

{{/* Variables communes au service et au Job de migration. */}}
{{- define "catalog-service.databaseEnv" -}}
- name: CATALOG_DATABASE
  valueFrom:
    secretKeyRef:
      name: {{ required "database.existingSecret est obligatoire (Secret créé par infra/data)" .Values.database.existingSecret }}
      key: {{ .Values.database.connectionStringKey }}
# Doit rester après CATALOG_DATABASE : Kubernetes ne remplace $(...) que par une variable déjà lue.
- name: ConnectionStrings__Catalog
  value: "$(CATALOG_DATABASE);Maximum Pool Size={{ .Values.database.maxPoolSize }}"
{{- end -}}

{{/* Conteneur durci : non-root, système de fichiers en lecture seule, aucune capacité Linux. */}}
{{/*
Contexte de sécurité du pod : aucun conteneur ne tourne en root, filtre seccomp par défaut.
L'UID reste celui de l'image (Dockerfile), pour ne pas l'écrire à deux endroits.
*/}}
{{- define "catalog-service.podSecurityContext" -}}
runAsNonRoot: true
seccompProfile:
  type: RuntimeDefault
{{- end -}}

{{- define "catalog-service.securityContext" -}}
runAsNonRoot: true
allowPrivilegeEscalation: false
readOnlyRootFilesystem: true
capabilities:
  drop: ["ALL"]
seccompProfile:
  type: RuntimeDefault
{{- end -}}
