# Backup y recuperación ante desastres

## Alcance y objetivos

Este procedimiento cubre MongoDB Atlas, el bucket privado de imágenes S3, la
EC2 de `us-east-2` y la reconstrucción declarativa con Terraform. No contiene
credenciales ni ejecuta operaciones automáticamente.

Objetivos iniciales, sujetos a aprobación operativa:

| Componente | RPO objetivo | RTO objetivo | Mecanismo objetivo |
|---|---:|---:|---|
| MongoDB Atlas | 1 hora | 4 horas | Continuous Backup/PITR y restore a cluster temporal |
| S3 imágenes | 15 minutos | 2 horas | Versioning, copia a bucket separado y, opcionalmente, Cross-Region Replication |
| EC2/API | 24 horas | 2 horas | AMI o snapshots EBS; reconstrucción por Terraform |
| Terraform state | 1 hora | 2 horas | Backend S3 versionado + locking DynamoDB |

RPO/RTO son metas, no evidencia de que los servicios estén configurados para
cumplirlas. Registrar cada prueba de restore en la tabla al final.

## Reglas de seguridad

- Ejecutar en la cuenta y región correctas; confirmar `AWS_ACCOUNT_ID`,
  `AWS_REGION` y el entorno antes de cualquier comando.
- Usar AWS CLI con perfil/rol temporal o OIDC. Nunca poner claves, URIs, tokens,
  `.env`, `tfvars` reales ni service accounts en el repositorio.
- Restaurar primero en recursos temporales y aislarlos de producción. No cambiar
  el DNS ni apuntar la API productiva al restore sin autorización del responsable.
- No usar `--delete` en copias de backup. Eliminar un backup requiere una ventana
  aprobada y una segunda confirmación.
- Los comandos de este documento son ejemplos operativos; revisar nombres,
  IDs, costes y permisos antes de ejecutarlos.

## 1. MongoDB Atlas

### 1.1 Configurar y verificar snapshots

En Atlas Console, seleccionar el proyecto y cluster productivo, abrir **Backup**
y habilitar Cloud Backups/Continuous Backup según el plan contratado. Configurar
la retención mínima aprobada y una ventana de snapshot diario. El objetivo RPO de
1 hora requiere PITR/continuous backup; snapshots diarios por sí solos no lo
cumplen.

Verificar que existe un snapshot reciente y copiar su fecha/ID en el registro de
operación. Por CLI de Atlas, usando un perfil con permisos mínimos y valores
inyectados fuera de Git:

```bash
export ATLAS_PROJECT_ID='...'
export ATLAS_CLUSTER_NAME='...'
atlas backups snapshots list --projectId "$ATLAS_PROJECT_ID" --clusterName "$ATLAS_CLUSTER_NAME"
```

Si la versión del Atlas CLI no soporta el comando anterior, usar la Console o la
API oficial de Atlas. No guardar el token de Atlas en el script ni en el shell
history compartido.

### 1.2 Restore a cluster temporal

1. Solicitar el restore de un snapshot/PITR en Atlas Console o API.
2. Elegir un nombre temporal, por ejemplo `utttgo-restore-YYYYMMDD`, y una red
   o lista de IPs de pruebas separada.
3. Restaurar en un proyecto/cluster temporal con tamaño mínimo suficiente. Anotar
   el coste y establecer una expiración de eliminación.
4. Esperar a que Atlas marque el restore como disponible.
5. Obtener una URI temporal desde Atlas; nunca pegarla en Git ni en logs.
6. Validar índices críticos y conteos básicos con `mongosh` usando variables
   secretas fuera del repositorio:

```bash
mongosh "$MONGODB_RESTORE_URI" --eval 'db.users.countDocuments({}); db.orders.countDocuments({}); db.mediaAssets.countDocuments({}); db.runCommand({ ping: 1 })'
```

7. Ejecutar pruebas de lectura y consistencia de la aplicación contra el cluster
   temporal, sin enviar notificaciones, borrar datos ni crear pedidos reales.
8. Si el restore es correcto, documentar snapshot, hora, RPO observado, duración
   y resultado. El cluster temporal no se convierte en producción por inferencia.
9. Eliminar el cluster temporal y confirmar que no quedan recursos facturables.

### 1.3 Promoción o recuperación

La promoción requiere autorización explícita. Preparar una nueva variable de
conexión en el gestor de secretos de la instancia, aplicar el cambio por el
procedimiento aprobado y desplegar por SSM. Verificar `/health`, índices,
lectura autenticada controlada y logs. No escribir la URI en Terraform, Compose,
GitHub Actions ni logs.

## 2. S3: versioning y replicación opcional

### 2.1 Versioning

El bucket de imágenes debe permanecer privado y gestionado por Terraform. Antes
de activarlo, revisar retención y coste de versiones no actuales:

```bash
export AWS_REGION='us-east-2'
export S3_BUCKET='utttgo-images-...'
aws s3api get-bucket-versioning --bucket "$S3_BUCKET" --region "$AWS_REGION"
aws s3api get-public-access-block --bucket "$S3_BUCKET" --region "$AWS_REGION"
```

La activación permanente debe hacerse mediante Terraform, no manualmente:

```hcl
resource "aws_s3_bucket_versioning" "images" {
  bucket = aws_s3_bucket.images.id
  versioning_configuration { status = "Enabled" }
}
```

Después de aplicar con autorización, verificar `Status=Enabled`. Añadir una
política de lifecycle para versiones no actuales solo tras revisar la retención
legal/operativa. Versioning no sustituye una copia en otra cuenta o región.

### 2.2 Copia a bucket separado

Usar `scripts/ops/backup-s3.sh` para una copia no destructiva a un bucket de
backup. El destino debe tener Block Public Access, SSE, versioning y permisos
separados. La copia de objetos actuales no reproduce por sí sola todas las
versiones históricas; para eso usar S3 Batch Operations o un procedimiento
específico de versiones.

```bash
export S3_SOURCE_BUCKET='utttgo-images-...'
export S3_BACKUP_BUCKET='utttgo-backups-...'
export S3_BACKUP_PREFIX='images'
export AWS_REGION='us-east-2'
scripts/ops/backup-s3.sh
```

### 2.3 Replicación opcional

Para Cross-Region Replication, crear por Terraform un bucket destino en otra
región, habilitar versioning en ambos buckets y un IAM role de replicación con
permisos mínimos. Replicar `staging/` puede aumentar coste y conservar basura;
preferir `approved/` si el requisito de recuperación lo permite. Probar una
restauración de objeto y una eliminación/version delete marker antes de aprobar
la política. CRR no reemplaza una copia en otra cuenta.

## 3. AMI y snapshots de EC2

Identificar la instancia por tags, no por una IP escrita en scripts:

```bash
export AWS_REGION='us-east-2'
export INSTANCE_ID='i-...'
aws ec2 describe-instances --instance-ids "$INSTANCE_ID" --region "$AWS_REGION" \
  --query 'Reservations[0].Instances[0].{State:State.Name,Image:ImageId,Tags:Tags}'
```

Crear una AMI consistente durante una ventana de mantenimiento. `--no-reboot`
evita interrupción, pero no garantiza consistencia de datos escritos; la API es
stateless y los datos deben estar en Atlas/S3.

```bash
export AMI_NAME="utttgo-api-$(date -u +%Y%m%d-%H%M%S)"
aws ec2 create-image --instance-id "$INSTANCE_ID" --name "$AMI_NAME" \
  --description 'UTTT-GO recovery image; verify before use' --no-reboot \
  --region "$AWS_REGION"
```

Etiquetar la AMI y sus snapshots con proyecto, entorno, fecha, responsable y
retención. Esperar a que la imagen esté `available` antes de considerarla usable:

```bash
export AMI_ID='ami-...'
aws ec2 describe-images --image-ids "$AMI_ID" --region "$AWS_REGION" \
  --query 'Images[0].{State:State,Name:Name,BlockDeviceMappings:BlockDeviceMappings}'
```

No incluir el `.env` de la instancia en una AMI si contiene secretos. Validar el
procedimiento de bootstrap/SSM y restaurar secretos desde su fuente administrada.

## 4. Reconstrucción desde Terraform

1. Confirmar cuenta, región, backend remoto y lock de Terraform.
2. Recuperar el código de la versión aprobada y verificar que no haya secretos.
3. Inicializar el backend con configuración externa:

```powershell
terraform -chdir=infra/terraform init `
  -backend-config="bucket=$env:TF_STATE_BUCKET" `
  -backend-config="key=$env:TF_STATE_KEY" `
  -backend-config="region=$env:AWS_REGION" `
  -backend-config="dynamodb_table=$env:TF_LOCK_TABLE" `
  -backend-config="encrypt=true"
```

4. Ejecutar `terraform validate` y `terraform plan` con variables locales
   ignoradas por Git. Revisar especialmente EC2, EIP, IAM, S3, SSM y Budget.
5. Obtener aprobación del plan. No ejecutar `destroy` como paso de recuperación.
6. Aplicar Terraform en la cuenta/región aprobadas:

```powershell
terraform -chdir=infra/terraform apply -var-file=terraform.tfvars -var-file=budget.tfvars
```

7. Esperar SSM, instalar/validar Compose y desplegar una imagen inmutable por el
   flujo CD/SSM. No abrir SSH: el puerto 22 permanece cerrado.
8. Restaurar Atlas/S3 por sus procedimientos anteriores y proporcionar secretos
   mediante el mecanismo operativo de la instancia, nunca por Git o AMI.
9. Verificar `GET /health`, 2 réplicas, Redis, logs CloudWatch, TLS y smoke
   autenticado controlado. Registrar el DEP y el RTO observado.

Si se recupera una AMI en vez de una instancia nueva, conservar Terraform como
fuente de autoridad: importar o reconciliar el recurso solo después de revisar
el plan; no dejar infraestructura creada manualmente fuera del estado.

## Prueba de restore

Registrar una fila por ejercicio. La prueba debe usar datos no sensibles o
anonimizados y destruir recursos temporales al terminar.

| Fecha | Responsable | Componente/backup | Restore ejecutado | Resultado | RPO observado | RTO observado | Evidencia/enlace |
|---|---|---|---|---|---|---|---|
| ____ | ____ | ____ | ____ | ____ | ____ | ____ | ____ |
| ____ | ____ | ____ | ____ | ____ | ____ | ____ | ____ |

## Cierre de incidente

Conservar el snapshot/AMI y logs de la operación según retención aprobada,
confirmar que no quedaron clusters, volúmenes, IPs o buckets temporales, rotar
credenciales expuestas durante el incidente y actualizar esta tabla. Un restore
exitoso de prueba no autoriza por sí solo una recuperación productiva.
