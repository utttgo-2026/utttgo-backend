# Migración del estado de Terraform a S3

Esta guía prepara la migración del estado local de
`infra/terraform/` al bucket S3 versionado con locks DynamoDB. La migración es
manual y no debe ejecutarse desde CI. El bootstrap y el stack principal son
estados distintos:

- `infra/terraform/bootstrap/` conserva estado local porque crea el bucket y la
  tabla que el backend necesita.
- `infra/terraform/` usa `backend "s3" {}` y recibe toda la configuración por
  `-backend-config`.

## 1. Crear el backend

Desde la raíz del repositorio, define valores locales. No los escribas en un
archivo versionado:

```powershell
$env:AWS_REGION = "us-east-2"
$env:TF_STATE_BUCKET = "replace-with-the-bootstrap-bucket"
$env:TF_STATE_KEY = "utttgo/dev/terraform.tfstate"
$env:TF_LOCK_TABLE = "utttgo-terraform-locks"
$env:TF_VAR_alert_email = "replace-with-alert-email@example.com"
```

El bootstrap mantiene su estado local independiente. Ejecuta manualmente:

```powershell
terraform -chdir=infra/terraform/bootstrap init
terraform -chdir=infra/terraform/bootstrap plan -var="state_bucket_name=$env:TF_STATE_BUCKET" -var="aws_region=$env:AWS_REGION" -var="lock_table_name=$env:TF_LOCK_TABLE"
terraform -chdir=infra/terraform/bootstrap apply -var="state_bucket_name=$env:TF_STATE_BUCKET" -var="aws_region=$env:AWS_REGION" -var="lock_table_name=$env:TF_LOCK_TABLE"
```

Confirma que el bucket tiene versioning, SSE-S3 y bloqueo de acceso público, y
que la tabla tiene `LockID` como clave de partición antes de continuar.

## 2. Respaldo previo obligatorio

No borres ni renombres el estado local hasta confirmar que la migración terminó.
Desde PowerShell 5.1, crea una copia con un nombre local ignorado por Git:

```powershell
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
Copy-Item -LiteralPath "infra/terraform/terraform.tfstate" -Destination "infra/terraform/terraform.tfstate.$stamp.pre-s3-migration.backup"
Copy-Item -LiteralPath "infra/terraform/terraform.tfstate.backup" -Destination "infra/terraform/terraform.tfstate.backup.$stamp.pre-s3-migration.backup" -ErrorAction SilentlyContinue
```

Comprueba que existen los respaldos antes de continuar:

```powershell
Test-Path -LiteralPath "infra/terraform/terraform.tfstate"
Test-Path -LiteralPath "infra/terraform/terraform.tfstate.$stamp.pre-s3-migration.backup"
```

## 3. Migrar el estado

Este es el comando exacto que mueve el estado local al backend remoto. Terraform
pedirá confirmación antes de copiarlo:

```powershell
terraform -chdir=infra/terraform init -migrate-state `
  -backend-config="bucket=$env:TF_STATE_BUCKET" `
  -backend-config="key=$env:TF_STATE_KEY" `
  -backend-config="region=$env:AWS_REGION" `
  -backend-config="dynamodb_table=$env:TF_LOCK_TABLE" `
  -backend-config="encrypt=true"
```

Después de aceptar la migración, verifica que Terraform usa el backend S3 sin
crear cambios:

```powershell
terraform -chdir=infra/terraform plan `
  -var-file=budget.tfvars `
  -var="alert_email=$env:TF_VAR_alert_email"
```

El plan debe revisarse por separado. La migración no equivale a un `apply` y
esta guía no autoriza aplicar los cambios de infraestructura pendientes.

## 4. Rollback

El rollback conserva el estado remoto y vuelve temporalmente el stack a un
estado local. No borres el bucket ni la tabla hasta cerrar la incidencia.

Primero descarga una copia exacta del estado remoto mientras el backend S3 sigue
configurado. En PowerShell 5.1 usa `cmd.exe` para evitar que la redirección
convierta el JSON a UTF-16:

```powershell
cmd /c "terraform -chdir=infra/terraform state pull > infra/terraform/terraform.tfstate.remote.rollback"
```

Comenta temporalmente `backend "s3" {}` en
`infra/terraform/main.tf`, copia el estado remoto al nombre local y reinicializa
el backend local:

```powershell
Copy-Item -LiteralPath "infra/terraform/terraform.tfstate.remote.rollback" -Destination "infra/terraform/terraform.tfstate"
terraform -chdir=infra/terraform init -reconfigure
terraform -chdir=infra/terraform state list
```

Verifica el plan local antes de cualquier cambio:

```powershell
terraform -chdir=infra/terraform plan -var-file=budget.tfvars -var="alert_email=$env:TF_VAR_alert_email"
```

Para volver al backend S3, restaura `backend "s3" {}` y repite el comando de
`terraform init -migrate-state` de la sección 3. El bucket versionado permite
recuperar una versión anterior del objeto de estado, pero la restauración debe
ser coordinada y nunca debe sobrescribir el estado mientras exista otra
ejecución de Terraform activa.

## Prohibiciones

- No ejecutar `terraform apply` como parte de esta preparación.
- No ejecutar la migración desde CI.
- No guardar bucket, key, credenciales o correos reales en el bloque backend,
  `*.tfvars` versionados, logs o comandos registrados.
- No eliminar el estado local ni los respaldos hasta verificar el backend S3 y
  el locking DynamoDB manualmente.
