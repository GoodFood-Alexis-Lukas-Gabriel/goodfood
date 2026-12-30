{{/* Nom complet des ressources : <release>-spring-cloud-gateway, ou spring-cloud-gateway si la release s'appelle ainsi. */}}
{{- define "spring-cloud-gateway.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name .Chart.Name | trunc 63 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{- define "spring-cloud-gateway.selectorLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{- define "spring-cloud-gateway.labels" -}}
{{ include "spring-cloud-gateway.selectorLabels" . }}
app.kubernetes.io/version: {{ .Values.image.tag | quote }}
app.kubernetes.io/part-of: goodfood
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{- define "spring-cloud-gateway.image" -}}
{{ .Values.image.repository }}:{{ .Values.image.tag }}
{{- end -}}

{{/*
Contexte de sécurité du pod : aucun conteneur ne tourne en root, filtre seccomp par défaut.
L'UID reste celui de l'image (Dockerfile), pour ne pas l'écrire à deux endroits.
*/}}
{{- define "spring-cloud-gateway.podSecurityContext" -}}
runAsNonRoot: true
seccompProfile:
  type: RuntimeDefault
{{- end -}}

{{/* Conteneur durci : non-root, système de fichiers en lecture seule, aucune capacité Linux. */}}
{{- define "spring-cloud-gateway.securityContext" -}}
runAsNonRoot: true
allowPrivilegeEscalation: false
readOnlyRootFilesystem: true
capabilities:
  drop: ["ALL"]
seccompProfile:
  type: RuntimeDefault
{{- end -}}
