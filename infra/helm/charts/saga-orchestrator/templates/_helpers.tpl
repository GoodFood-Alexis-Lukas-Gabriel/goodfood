{{/* Nom complet des ressources : <release>-saga-orchestrator, ou saga-orchestrator si la release s'appelle ainsi. */}}
{{- define "saga-orchestrator.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name .Chart.Name | trunc 63 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{- define "saga-orchestrator.baseLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{/* Pods de la Saga. « component » écarte le pod du Job de migration. */}}
{{- define "saga-orchestrator.selectorLabels" -}}
{{ include "saga-orchestrator.baseLabels" . }}
app.kubernetes.io/component: orchestrator
{{- end -}}

{{- define "saga-orchestrator.labels" -}}
{{ include "saga-orchestrator.baseLabels" . }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
app.kubernetes.io/part-of: goodfood
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{- define "saga-orchestrator.image" -}}
{{ .Values.image.repository }}:{{ .Values.image.tag }}
{{- end -}}

{{/* Variables communes au service et au Job de migration. */}}
{{- define "saga-orchestrator.databaseEnv" -}}
- name: ConnectionStrings__Sagas
  valueFrom:
    secretKeyRef:
      name: {{ required "database.existingSecret est obligatoire (Secret créé hors Git, GF-67)" .Values.database.existingSecret }}
      key: {{ .Values.database.connectionStringKey }}
{{- end -}}

{{/*
Contexte de sécurité du pod : aucun conteneur ne tourne en root, filtre seccomp par défaut.
L'UID reste celui de l'image (Dockerfile), pour ne pas l'écrire à deux endroits.
*/}}
{{- define "saga-orchestrator.podSecurityContext" -}}
runAsNonRoot: true
seccompProfile:
  type: RuntimeDefault
{{- end -}}

{{/* Conteneur durci : non-root, système de fichiers en lecture seule, aucune capacité Linux. */}}
{{- define "saga-orchestrator.securityContext" -}}
runAsNonRoot: true
allowPrivilegeEscalation: false
readOnlyRootFilesystem: true
capabilities:
  drop: ["ALL"]
seccompProfile:
  type: RuntimeDefault
{{- end -}}
