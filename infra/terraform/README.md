# Terraform — UTTT-GO Backend en AWS

IaC del stack de DEC-018/020/021/025 (región `us-east-2`, cuenta de desarrollo).

## Topología desplegada (DEC-025, aplicada y verificada el 2026-12-10)

| Rol | Nombre | Instancia | Zona | IP privada | IP pública |
|---|---|---|---|---|---|
| `primary` | `utttgo-dev-api` | `i-0394b36c6c435e08d` | `us-east-2b` | `172.31.24.239` | `3.129.142.54` (EIP) |
| `secondary` | `utttgo-dev-api-2` | `i-0c4781c714ac72be4` | `us-east-2a` | `172.31.1.219` | `3.16.207.151` |

- **Primaria**: Nginx con TLS (Let's Encrypt), Redis con `requirepass` publicado
  solo en su IP privada, y 2 réplicas de la API. Es el único punto de entrada
  público.
- **Secundaria**: 1 réplica de la API, sin Nginx ni TLS. Usa el Redis de la
  primaria por IP privada (`REDIS_PRIVATE_HOST`) y publica la API solo en su IP
  privada (`NODE_BIND_IP`, puerto 8080).
- **Balanceo**: Nginx en la primaria reparte entre `api` (sus réplicas) y
  `172.31.1.219:8080` (`SECONDARY_API_UPSTREAM`).
- **Limitaciones declaradas**: la primaria y su Redis son puntos únicos. Si la
  primaria cae, la URL pública y el Redis compartido caen con ella, y la
  secundaria deja de servir tráfico público. El estado de Terraform es local.

## Recursos declarados

| Recurso | Nombre | Notas |
|---|---|---|
| EC2 (×`api_node_count`) | `utttgo-dev-api` (índice 0), `utttgo-dev-api-2` (índice 1) | t3.micro, Ubuntu 24.04, IMDSv2 (hop limit 2); tag `Role` = `primary`/`secondary` |
| Elastic IP | `3.129.142.54` | fija, asociada a la primaria (índice 0) |
| Security Group | `utttgo-api-dev-*` | ingress **80/443** desde Internet; **6379 y 8080 solo desde el propio SG** (DEC-025); el 22 está cerrado (administración por SSM) |
| S3 | `utttgo-images-*` | privado, Block Public Access, SSE, CORS estricto (vacío por defecto) |
| IAM | rol de la instancia + `utttgo-dev-github-actions-deploy` | CloudWatch Logs, SSM y S3 mínimo para `staging/*`; CI no recibe S3 |
| CloudWatch Logs | `/utttgo/api/dev` | alimentado por el driver `awslogs` de Docker (DEC-021) |
| CloudWatch/SNS | `${project}-${environment}-alerts` | CPU EC2 y status check por instancia (dos alarmas cada una); filtros de 5xx, latencia, FCM, Redis/Mongo; suscripción `alert_email` |
| SSM | `utttgo-dev-deploy` | documento de despliegue ejecutado por CD-1 |
| Budget | `utttgo-dev-zero-cost-guard` | COST mensual, umbral 0 %, `prevent_destroy` |

## Bootstrap y estado remoto

**Estado real (2026-12-10):** el estado del stack principal es **local**
(`infra/terraform/terraform.tfstate`, ignorado por Git). El bucket y la tabla de
locks del bootstrap **no se han creado**, así que la migración a S3 descrita en
[la guía](../../docs/infra/terraform-state-migration.md) sigue pendiente. El
bloque `backend "s3" {}` de `main.tf` no se puede inicializar sin ella: la
aplicación de DEC-025 se hizo con un `backend_override.tf` temporal (backend
`local`) que se borró después; no queda en el repositorio.

Antes de usar el backend S3, crea el bucket versionado y la tabla de locks desde
`infra/terraform/bootstrap/`, con su estado local separado. Luego migra el estado
según la guía. Siempre pasa `bucket`, `key`, `region`, `dynamodb_table` y `encrypt`
mediante `-backend-config`.

Copia de seguridad del estado local: `terraform.tfstate.bak-manual` (creada antes
de la aplicación de DEC-025). Es un artefacto local, ignorado por Git.

## Uso

```powershell
terraform init `
  -backend-config="bucket=$env:TF_STATE_BUCKET" `
  -backend-config="key=$env:TF_STATE_KEY" `
  -backend-config="region=$env:AWS_REGION" `
  -backend-config="dynamodb_table=$env:TF_LOCK_TABLE" `
  -backend-config="encrypt=true"
terraform plan  -var-file=budget.tfvars -var-file=terraform.tfvars
terraform apply -var-file=budget.tfvars -var-file=terraform.tfvars
```

`budget.tfvars` contiene el correo suscriptor del Budget y **está ignorado por Git**
(`*.tfvars`); también puede inyectarse con `TF_VAR_budget_alert_email`.
El correo debe ser institucional `@uttt.edu.mx`: la variable lo valida y el `apply`
falla si falta, para no destruir en silencio la alerta de costo.

La variable `alert_email` es obligatoria para crear la suscripción de email del
topic SNS de alarmas. AWS envía un correo de confirmación; la suscripción queda
`PendingConfirmation` hasta que el destinatario la acepta. Puede inyectarse con
`TF_VAR_alert_email` o en un archivo `*.tfvars` local ignorado por Git.

Las alarmas de memoria y disco están pendientes: la EC2 actual no instala el
CloudWatch Agent. El driver `awslogs` solo publica logs y no genera métricas de
memoria/disco. Cuando se apruebe instalar el agente, habrá que añadir su
bootstrap, permisos IAM y alarmas para `CWAgent/mem_used_percent` y
`CWAgent/disk_used_percent`.

Los filtros de logs esperan JSON con estos campos: `statusCode` numérico para
5xx, `elapsedMs` numérico para latencia de al menos 1000 ms y `message` textual
que contenga `FCM`, `Redis` o `Mongo`. Si el formato real del logger no publica
esos campos, los filtros no producirán métricas hasta normalizar el contrato de
logs.

## OIDC de CD-1 en GitHub Actions

CD-1 usa el rol OIDC creado por este Terraform. Configura
`AWS_DEPLOY_ROLE_ARN` como variable, no como secreto, en el environment
`production` de GitHub Actions. El workflow exige `id-token: write` y restringe
el trust policy al repositorio, rama y environment aprobados.

El usuario IAM de claves se conserva temporalmente como fallback administrado por
Terraform hasta validar OIDC en producción. No lo uses en el workflow nuevo:

```bash
aws iam create-access-key --user-name utttgo-dev-github-actions-deploy
```

Si se necesita rollback antes de la validación, guarda el `AccessKeyId` y el
`SecretAccessKey` como secretos del repositorio (**Settings → Secrets and
variables → Actions**):

| Secreto | Valor |
|---|---|
| `AWS_ACCESS_KEY_ID` | `AccessKeyId` de la salida anterior |
| `AWS_SECRET_ACCESS_KEY` | `SecretAccessKey` de la salida anterior |

La clave **no** se escribe en Terraform, en el estado ni en el repositorio. El
usuario solo puede enviar comandos SSM y leer los logs del grupo de la API.
Rotar la clave: `aws iam delete-access-key` + `create-access-key` y actualizar el secreto.

## Verificación del Budget y de los logs

```bash
# Costo real del mes
aws ce get-cost-and-usage --time-period Start=2026-11-01,End=2026-11-12 \
  --granularity MONTHLY --metrics BlendedCost

# Notificaciones del Budget (el CLI no las expone en describe-budget:
# requiere la operación DescribeNotificationsForBudget o la consola)
aws budgets describe-budget --account-id <cuenta> --budget-name utttgo-dev-zero-cost-guard --debug

# Logs de los contenedores
aws logs tail /utttgo/api/dev --since 10m
```

## Notas de operación

- El `description` del Security Group conserva el texto histórico porque en el
  proveedor de AWS es `ForceNew`: cambiarlo recrearía la instancia y perdería el
  `.env` del servidor. El estado real de la exposición está en la etiqueta
  `Ingress` y se corrige en el próximo reemplazo consciente de la instancia.
- `ami` y `user_data` están en `ignore_changes`: cambiarlos obligaría a recrear
  la instancia. El rollover de AMI se decide en una ventana de mantenimiento.
- `api_node_count` (por defecto 2) decide cuántas EC2 existen. Ponerlo en 1 con
  el estado actual destruiría la secundaria; la primaria no se toca.
- Los bloques `moved` de `main.tf` conservan la primaria (antes `aws_instance.api`,
  ahora `aws_instance.api[0]`) y sus alarmas. Quítalos solo después de que el estado
  de todos los entornos ya los haya aplicado.
- La secundaria va en `us-east-2a` (`secondary_availability_zone`) porque la
  primaria existente está en `us-east-2b`.
- Mientras no se ejecute la migración, el estado existente sigue siendo local y
  está fuera de Git. Después de migrar, el stack principal usa S3 con locking
  DynamoDB; el bootstrap conserva su estado local independiente.
- El rol de la EC2 puede operar únicamente objetos bajo `staging/*` del bucket de
  imágenes con `s3:PutObject`, `s3:GetObject` y `s3:DeleteObject`. No tiene
  `s3:ListBucket`, permisos sobre el bucket raíz ni acceso S3 el usuario de CI.
- `allowed_origins = []` mantiene CORS deshabilitado para el cliente nativo Expo.
  Si se incorpora un cliente web, declarar únicamente orígenes HTTPS explícitos;
  el comodín `*` está prohibido por la validación.
