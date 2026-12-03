{{/*
Expand the name of the chart.
*/}}
{{- define "easytrade.name" -}}
{{- default .Chart.Name .Values.nameOverride | trunc 63 | trimSuffix "-" }}
{{- end }}

{{/*
Create a default fully qualified app name.
We truncate at 63 chars because some Kubernetes name fields are limited to this (by the DNS naming spec).
If release name contains chart name it will be used as a full name.
*/}}
{{- define "easytrade.fullname" -}}
{{- if .Values.fullnameOverride }}
{{- .Values.fullnameOverride | trunc 63 | trimSuffix "-" }}
{{- else }}
{{- $name := default .Chart.Name .Values.nameOverride }}
{{- if contains $name .Release.Name }}
{{- .Release.Name | trunc 63 | trimSuffix "-" }}
{{- else }}
{{- printf "%s-%s" .Release.Name $name | trunc 63 | trimSuffix "-" }}
{{- end }}
{{- end }}
{{- end }}

{{/*
Create chart name and version as used by the chart label.
*/}}
{{- define "easytrade.chart" -}}
{{- printf "%s-%s" .Chart.Name .Chart.Version | replace "+" "_" | trunc 63 | trimSuffix "-" }}
{{- end }}

{{/*
Common labels
*/}}
{{- define "easytrade.labels" -}}
helm.sh/chart: {{ include "easytrade.chart" . }}
{{ include "easytrade.selectorLabels" . }}
{{- if .Chart.AppVersion }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
{{- end }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
{{- with .Values.global.labels }}
{{ toYaml . }}
{{- end }}
{{- end }}

{{/*
Selector labels
*/}}
{{- define "easytrade.selectorLabels" -}}
app.kubernetes.io/name: {{ include "easytrade.name" . }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end }}

{{/*
Name of the Secret holding the database password.
Uses global.database.existingSecret.name if set, otherwise the chart-managed secret.
*/}}
{{- define "easytrade.dbPasswordSecretName" -}}
{{- .Values.global.database.existingSecret.name | default (printf "%s-db-password" .Release.Name) -}}
{{- end }}

{{/*
Key within the database password Secret.
*/}}
{{- define "easytrade.dbPasswordSecretKey" -}}
{{- .Values.global.database.existingSecret.key | default "password" -}}
{{- end }}

{{/*
Create the name of the service account to use
*/}}
{{- define "easytrade.serviceAccountName" -}}
{{- if .Values.serviceAccount.create }}
{{- default (include "easytrade.fullname" .) .Values.serviceAccount.name }}
{{- else }}
{{- default "default" .Values.serviceAccount.name }}
{{- end }}
{{- end }}

{{/*
Name of the Secret holding the Dynatrace Feature Management SDK key.
Uses global.featureManagement.existingSecret.name if set, otherwise the chart-managed secret.
*/}}
{{- define "easytrade.featureManagementSecretName" -}}
{{- .Values.global.featureManagement.existingSecret.name | default (printf "%s-feature-management" .Release.Name) -}}
{{- end }}

{{/*
Key within the Feature Management SDK key Secret. existingSecret.key only applies to an
existing Secret; the chart-managed Secret always stores the key under "sdkKey".
*/}}
{{- define "easytrade.featureManagementSecretKey" -}}
{{- if .Values.global.featureManagement.existingSecret.name -}}
{{- .Values.global.featureManagement.existingSecret.key | default "sdkKey" -}}
{{- else -}}
sdkKey
{{- end -}}
{{- end }}
