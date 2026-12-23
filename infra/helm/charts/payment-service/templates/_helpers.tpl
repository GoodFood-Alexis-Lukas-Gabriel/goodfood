{{/* Nom complet des ressources : <release>-payment-service, ou payment-service si la release s'appelle ainsi. */}}
{{- define "payment-service.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name .Chart.Name | trunc 63 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{- define "payment-service.baseLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{/* Pods de l'API, ceux que le Service sert. « component » écarte le pod du Job de migration. */}}
{{- define "payment-service.selectorLabels" -}}
{{ include "payment-service.baseLabels" . }}
app.kubernetes.io/component: api
{{- end -}}

{{- define "payment-service.labels" -}}
{{ include "payment-service.baseLabels" . }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
app.kubernetes.io/part-of: goodfood
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{- define "payment-service.image" -}}
{{ .Values.image.repository }}:{{ .Values.image.tag }}
{{- end -}}

{{/* Variables communes au service et au Job de migration. */}}
{{- define "payment-service.databaseEnv" -}}
- name: DATABASE_HOST
  value: {{ .Values.database.host | quote }}
- name: DATABASE_PORT
  value: {{ .Values.database.port | quote }}
- name: DATABASE_NAME
  value: {{ .Values.database.name | quote }}
- name: DATABASE_USER
  value: {{ .Values.database.user | quote }}
- name: DATABASE_PASSWORD
  valueFrom:
    secretKeyRef:
      name: {{ required "database.existingSecret est obligatoire (Secret créé hors Git, GF-67)" .Values.database.existingSecret }}
      key: {{ .Values.database.passwordKey }}
{{- end -}}

{{/* Conteneur durci : non-root, système de fichiers en lecture seule, aucune capacité Linux. */}}
{{/*
Contexte de sécurité du pod : aucun conteneur ne tourne en root, filtre seccomp par défaut.
L'UID reste celui de l'image (Dockerfile), pour ne pas l'écrire à deux endroits.
*/}}
{{- define "payment-service.podSecurityContext" -}}
runAsNonRoot: true
seccompProfile:
  type: RuntimeDefault
{{- end -}}

{{- define "payment-service.securityContext" -}}
runAsNonRoot: true
allowPrivilegeEscalation: false
readOnlyRootFilesystem: true
capabilities:
  drop: ["ALL"]
seccompProfile:
  type: RuntimeDefault
{{- end -}}
