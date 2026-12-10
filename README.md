# UTTT-GO Backend API

API RESTful en **.NET 10 (Monolito Modular)** para la plataforma de venta de alimentos universitarios de la **Universidad Tecnológica de Tula-Tepeji (UTTT)**.

El backend planifica un catálogo de productos independientes de cada vendedor, búsqueda y filtros para comparar alimentos de distintos vendedores, autenticación y contratos para pedidos, chat y notificaciones. El proyecto sigue **Spec-Driven Development (SDD)**: constitución, specs, planes y tareas anteceden al código. El inventario API de 42 fichas sigue pendiente de conciliación formal para los contratos afectados.

---

## Descripción

UTTT-GO conecta a estudiantes, docentes y personal de la UTTT con vendedores de alimentos dentro y alrededor del campus. El backend:

- Prevê un **catálogo de productos propios de cada vendedor**, con ingredientes, precio, existencias y disponibilidad.
- Permite buscar/filtrar opciones de distintos vendedores por datos y calificaciones disponibles; API-016 de ofertas compartidas **queda retirada** por DEC-019 (no se implementa ni se redirige; la cubre API-011).
- Reserva stock de forma **atómica** al crear un pedido y lo libera al rechazar o cancelar.
- Autentica con **Supabase Auth** y autoriza por rol y por recurso.
- Modera las imágenes de producto con **Amazon Rekognition**.
- Notifica cambios de pedido con **Firebase Cloud Messaging**.

Reglas de negocio del MVP:

- Sin carrito (BR-001).
- Pago en efectivo presencial (BR-003).
- Sin menús, horarios ni franjas de entrega (BR-004).
- Cada producto pertenece a un vendedor y contiene precio/stock; el comprador no fija esos importes al pedir.
- Productos pausados, agotados o en categorías inactivas no son comprables; la eliminación de producto necesita ficha API nueva.
- Al eliminar cuenta se elimina información propia; chat temporal se purga dentro de tres días de completarse el pedido; recuperación por enlace al correo registrado.

---

## Arquitectura y Stack

| Capa / Servicio | Tecnología |
|---|---|
| Runtime | .NET 10 LTS · C# 14 · ASP.NET Core 10 |
| Arquitectura | Monolito modular con módulos previstos `IdentityAndUsers`, `Catalog`, `Orders`, `Chat`, `Notifications` |
| Base de datos | MongoDB Atlas 7.x (driver oficial) |
| Autenticación | Supabase Auth (JWT) + roles y revocación en Redis |
| Caché | Redis 7 (contenedor local y en la EC2; sin ElastiCache por costo $0, DEC-018) |
| Almacenamiento de imágenes | Amazon S3 bucket privado con URLs presignadas del backend |
| Moderación de contenido | Amazon Rekognition |
| Notificaciones push | Firebase Cloud Messaging (FCM) |
| Tiempo real | SignalR con backplane de Redis |
| Infraestructura | AWS: 2 × EC2 t3.micro (primaria con Elastic IP + Nginx + 2 réplicas; secundaria con 1 réplica) · Terraform |
| Pruebas | xUnit · Testcontainers (MongoDB/Redis) · dobles o emulación S3 |

Las decisiones de arquitectura y las reglas transversales están en [`docs/constitution.md`](docs/constitution.md). El manual operativo de agentes y convenciones está en [`AGENTS.md`](AGENTS.md).

### Principios clave

1. **Contratos primero:** OpenAPI/HTTP documentados en cada spec antes de implementar.
2. **Aislamiento por módulo:** cada módulo expone su API interna; no hay acceso directo a colecciones de otro módulo.
3. **Seguridad por defecto:** fail-closed en autenticación, rate limiting distribuido, secretos fuera del repositorio.
4. **Precio como `decimal`/`Decimal128`:** nunca `float` ni `double`.
5. **Trazabilidad:** todo requisito (`RF-xx`) mapea a endpoint, tarea y prueba.

---

## Metodología: Spec-Driven Development (SDD)

**Migración documental por lotes:** [matriz y árbol de tres bloques](docs/migracion-sdd.md) (1 arquitectura/base, 2 fichas atómicas por endpoint o función, 3 infraestructura). El [CHECKLIST_PR.md](CHECKLIST_PR.md) y los cinco agentes [@spec-keeper](.opencode/agents/spec-keeper.md), [@endpoint-builder](.opencode/agents/endpoint-builder.md), [@infra-builder](.opencode/agents/infra-builder.md), [@security-reviewer](.opencode/agents/security-reviewer.md) y [@traceability-clerk](.opencode/agents/traceability-clerk.md) detallan el procedimiento y los permisos. El lote 0 preparó las herramientas; el lote 1 separa la fase 00 en cuatro tríos del bloque 1 y conserva sus originales en `_archivo/`. Las fases 02/03 aún usan sus rutas históricas; ninguna ficha nueva hereda aprobación por traslado. Los [skills de OpenCode](.opencode/skills/) solo enlazan a [las guías originales](skills/). Un PR por lote con CI verde antes de fusionar.

Cada fase funcional sigue el mismo pipeline, en este orden y sin saltos:

```
docs/constitution.md
        ↓
specs/<bloque>/<ficha>/spec.md        → qué y por qué (RF, RNF, casos límite, contratos)
        ↓
specs/<bloque>/<ficha>/plan.md        → cómo (estructura, modelos, servicios, endpoints, pruebas)
        ↓
specs/<bloque>/<ficha>/task.md        → tareas verificables con "Hecho cuando"
        ↓
implementación + pruebas
```

### Especificaciones por fase

| Fase | Módulo | Artefactos |
|---|---|---|
| Bloque 1 (fase 00 histórica) | Arquitectura y contratos base; fichas pendientes de aprobación | [Base modular](specs/bloque-1-arquitectura/base-modular/spec.md) · [MongoDB](specs/bloque-1-arquitectura/persistencia-mongodb/spec.md) · [Redis](specs/bloque-1-arquitectura/redis-rate-limit-revocacion/spec.md) · [Contratos](specs/bloque-1-arquitectura/contratos-transversales/spec.md) · [Original archivado](specs/_archivo/phase-00-constitution/00-01-principles-stack/spec.md) |
| `phase-02-auth-users` | Autenticación, usuarios y perfiles de vendedor | [`spec.md`](specs/phase-02-auth-users/spec.md) · [`plan.md`](specs/phase-02-auth-users/plan.md) · [`task.md`](specs/phase-02-auth-users/task.md) |
| `phase-03-catalog-offers` (nombre histórico) | Productos independientes por vendedor; Sprint 1 (vendedor) aprobado por DEC-019, Sprint 2 (catálogo) pendiente de aprobación | [`spec.md`](specs/phase-03-catalog-offers/spec.md) · [`plan.md`](specs/phase-03-catalog-offers/plan.md) · [`task.md`](specs/phase-03-catalog-offers/task.md) |

El estado de decisiones, pendientes y mapa de colecciones se mantiene en [`memoria.md`](memoria.md).

---

## Estructura del repositorio

```text
.
├── docs/
│   └── constitution.md          # Fuente de verdad: stack, reglas de negocio, seguridad
├── specs/
│   ├── bloque-1-arquitectura/    # Cuatro tríos: base, MongoDB, Redis y contratos
│   ├── _archivo/phase-00-constitution/ # Trío original intacto, no vigente
│   ├── phase-02-auth-users/
│   └── phase-03-catalog-offers/
├── skills/                      # Guías operativas reutilizables
├── AGENTS.md                    # Manual de agentes, roles y comandos
├── memoria.md                   # Decisiones, historial y pendientes
├── UTTTGO.Backend.slnx          # Solución real (.NET 10)
├── src/UTTTGO.Api/              # Proyecto real, Controllers y plantilla de API
├── material/                    # PDF académico, historias y 42 fichas originales
├── .gitignore
└── README.md
```

Las 42 fichas del Excel no se modifican sin aprobación. `docs/academic-requirements-phase-02.md` coteja el PDF oficial con la fase 02; `docs/traceability.md` vincula sus siete rutas prioritarias a HU/UI/PB. `src/UTTTGO.Api` incluye API-001/002 locales candidatas y `tests/UtttGo.UnitTests/`, `tests/UtttGo.IntegrationTests/` y `tests/UtttGo.SecurityTests/` las verifican **solo con dobles**, sin servicios externos (`docs/qa-api-001.md`, `docs/qa-api-002.md`). `infra/terraform` **ya existe** con el stack AWS de DEC-018/020/021 (EC2, S3, IAM, CloudWatch Logs, SSM, Budget) validado y **aplicado en la cuenta real** (Elastic IP `3.129.142.54`), con el cierre de infraestructura verificado el 2026-11-11: Security Group sin el puerto 22, CD-1 por AWS Systems Manager, Budget con alerta institucional activa (costo del mes 0.00 USD) y logs de contenedores en CloudWatch Logs. `docker-compose.yml`, `docker-compose.prod.yml`, `Dockerfile`, `nginx/` y `setup.sh` materializan el despliegue en la EC2 (2 réplicas de la API + Redis + Nginx), **ya en ejecución y verificado** en la instancia.

**Gate académico documental:** el PDF exige SDD, pruebas, CI/CD, dos instancias en nube y costo cero; recomienda Terraform y sugiere herramientas concretas de IA, pero Terraform es **obligatorio por la constitución**, no por el PDF. El requisito estructural se resolvió con **DEC-018** (constitución v2.4): nube única AWS, una EC2 t3.micro ($0 en Free Tier) con **2 réplicas Docker Compose detrás de Nginx** como las «dos instancias». La evidencia de costo $0 quedó acreditada el 2026-11-11 con el **AWS Budget activo** (notificación `OK`, umbral 0 %) y Cost Explorer en 0.00 USD; el cierre de facturación del mes lo aporta el propietario.

---

## Requisitos previos

- [.NET SDK 10](https://dotnet.microsoft.com/) (LTS)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) con Docker Compose
- [Git](https://git-scm.com/)
- Opcional: Terraform 1.9+, AWS CLI (o solo variables de entorno), cuenta MongoDB Atlas y Free Tier de AWS para entornos remotos

Verifica la instalación:

```powershell
dotnet --version
docker --version
git --version
```

---

## Configuración local

### 1. Clonar el repositorio

```powershell
git clone https://github.com/utttgo-2026/utttgo-backend.git
cd utttgo-backend
```

### 2. Crear el archivo de entorno

Copia la plantilla **cuando se cree** y completa los valores locales. **Nunca comitees `.env`.**

```powershell
Copy-Item .env.example .env
```

```bash
# macOS / Linux
cp .env.example .env
```

Variables esperadas (los valores reales se solicitan al equipo o se obtienen de variables de entorno seguras / Supabase):

```dotenv
MONGODB_URI=mongodb://mongo:27017
MONGODB_DATABASE=utttgo
REDIS_URL=redis://redis:6379
SUPABASE_URL=https://<proyecto>.supabase.co
SUPABASE_ANON_KEY=
SUPABASE_JWKS_URL=
SUPABASE_JWT_SECRET=<desde-el-gestor-de-secretos>
SUPABASE_JWT_ISSUER=
SUPABASE_JWT_AUDIENCE=
S3_BUCKET_IMAGES=utttgo-images-local
AWS_REGION=us-east-2
MODERATION_MIN_CONFIDENCE=75
FIREBASE_PROJECT_ID=
```

> `.env.example` y `docker-compose.yml` ya existen en el repositorio. No crees archivos `.env` versionados ni subas credenciales.

### 3. Levantar el stack local

```powershell
docker compose up -d
```

| Servicio | Puerto | Uso |
|---|---|---|
| `api` (2 réplicas) | interno `8080` | API .NET 10 detrás de Nginx (estado stateless) |
| `nginx` | `80`, `443` | Proxy inverso y balanceo entre las 2 réplicas |
| `redis` | interno `6379` | Caché, rate limiting y revocación de JWT |
| `mongo` (perfil `local`) | `27017` | Espejo local de MongoDB Atlas |

MongoDB solo arranca con el perfil `local` (en la EC2 se usa Atlas):

```powershell
docker compose --profile local up -d
```

Para detener todo:

```powershell
docker compose --profile local down
```

### 4. Restaurar y ejecutar la API

```powershell
dotnet restore UTTTGO.Backend.slnx
dotnet run --project src/UTTTGO.Api/UTTTGO.Api.csproj
```

La URL/puerto depende de `launchSettings.json`. La sonda operativa está implementada; verifica `GET /health`:

```powershell
curl http://localhost:5001/health
```

Respuesta `200` cuando MongoDB y Redis responden:
```json
{"status":"Healthy","checks":{"mongodb":"Healthy","redis":"Healthy"}}
```
Si alguna dependencia crítica falla devuelve `503` con el contrato de error único (`correlationId`, `status`, `code: DEPENDENCY_UNAVAILABLE`, `message`), sin revelar cuál falló.

### 5. Ejecutar pruebas

```powershell
dotnet test
```

Los proyectos de pruebas existentes (`UtttGo.UnitTests`, `UtttGo.IntegrationTests`, `UtttGo.SecurityTests`) corren **con dobles**; la integración con Testcontainers y con emulación de S3 queda prevista y requiere Docker:

```powershell
dotnet test tests/UtttGo.UnitTests/UtttGo.UnitTests.csproj
dotnet test tests/UtttGo.IntegrationTests/UtttGo.IntegrationTests.csproj
dotnet test tests/UtttGo.SecurityTests/UtttGo.SecurityTests.csproj
```

---

## Despliegue en la EC2 (AWS)

El despliegue son **dos EC2 t3.micro** (Ubuntu 24.04) en `us-east-2` (DEC-025). La **primaria** (Elastic IP `3.129.142.54`) ejecuta Docker Compose con **2 réplicas de la API**, **Nginx** con TLS y **Redis 7** con contraseña, publicado solo en su IP privada. La **secundaria** ejecuta **1 réplica** de la API y usa el Redis de la primaria por IP privada. Nginx de la primaria reparte entre sus réplicas y la secundaria. Detalle y limitaciones en `infra/terraform/README.md` y `PROJECT_STATUS.md` § 4.3. `setup.sh` instala Docker, Docker Compose y Certbot, despliega el stack y emite el TLS:

```bash
# En la instancia, con el repositorio clonado (TLS por defecto: 3.129.142.54.nip.io, gratis)
sudo bash setup.sh

# Con un dominio propio (registro A apuntando a 3.129.142.54)
sudo bash setup.sh --domain api.tudominio.mx --email tu@correo.com

```

Sin `--domain` se usa `3.129.142.54.nip.io`: **nip.io** resuelve gratis el hostname a la Elastic IP y Let's Encrypt emite el certificado sin configurar DNS. Con `--domain` propio hace falta un registro A apuntando a `3.129.142.54` (Let's Encrypt no emite certificados para IP desnudas). El `.env` de la instancia debe tener los valores reales de Atlas, Supabase y S3 (el script lo crea desde `.env.example` si no existe).

El mismo flujo de TLS (`scripts/tls/provision-tls.sh`, idempotente: valida el certificado, emite si falta, renderiza `nginx/conf.d/tls.conf`, recarga Nginx y deja el hook de renovación) lo ejecuta **CD-1 en cada despliegue**. TLS es obligatorio: si Certbot, `nginx -t` o la sonda HTTPS fallan, el despliegue detiene el stack y no deja una ruta HTTP operativa. Se pueden fijar `TLS_DOMAIN` y `TLS_EMAIL` en el `.env` de la instancia. La guía para el equipo móvil (base HTTPS, OpenAPI y flujo de verificación de correo) está en [`docs/mobile-integration.md`](docs/mobile-integration.md).

```bash
docker compose ps
docker compose up -d --scale api=2
```

En la EC2 los logs de los contenedores se publican en **CloudWatch Logs** con el driver `awslogs` de Docker (grupo `/utttgo/api/dev`), por lo que `docker compose logs` no está disponible:

```bash
aws logs tail /utttgo/api/dev --since 10m
aws logs tail /utttgo/api/dev --follow
```

Notas operativas:

- El script es idempotente: reutiliza el Docker que ya instala el `user_data` de Terraform.
- El certificado vive en `/etc/letsencrypt` del host y Nginx lo monta en solo lectura; la renovación usa `certbot` con un hook que recarga Nginx.
- Redis no publica puertos: solo es alcanzable desde la red interna de Compose.
- El backend toma las credenciales de AWS por el Instance Profile (IMDSv2); por eso Terraform fija `http_put_response_hop_limit = 2` para que los contenedores alcancen IMDS.
- `app.UseHttpsRedirection()` no redirige dentro del contenedor porque no hay puerto HTTPS configurado: el TLS termina en Nginx. Interpretar `X-Forwarded-Proto` en el backend exige un cambio de middleware aprobado por AGENT-BE-01.

### CD automático (GitHub Actions)

`.github/workflows/cd-deploy.yml` despliega en la EC2 **solo cuando CI-1 (`ci-1.yml`) termina en verde en un push a `main`** (`workflow_run`, con verificación de resultado, evento y rama). El despliegue se hace por **AWS Systems Manager** (`aws ssm send-command` sobre el documento `utttgo-dev-deploy` declarado en Terraform): **no hay SSH** y el puerto 22 del Security Group está cerrado. El script remoto (`infra/ssm/deploy.sh`) descarga el SHA exacto verificado, ejecuta `docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build --scale api=2`, espera que las réplicas queden sanas, hace smoke HTTP, **aprovisiona o renueva el TLS** (`scripts/tls/provision-tls.sh`) con smoke HTTPS y deja la evidencia. Un despliegue manual (`workflow_dispatch`) exige indicar el motivo.

> El contenido del script remoto va **incrustado en el documento SSM** por Terraform (`file(".../deploy.sh")`): tras cambiar `infra/ssm/deploy.sh` hay que ejecutar `terraform apply` (local, con credenciales del propietario) para que CD-1 use la versión nueva. CD-1 **verifica esa sincronía** antes de desplegar (paso «Verificar sincronia del documento SSM»: si el documento difiere del repo, el run falla con la instrucción de aplicar Terraform) y después hace un smoke público de `https://3.129.142.54.nip.io/health`.

Variable que hay que configurar en el environment `production` de GitHub Actions:

| Variable | Valor |
|---|---|
| `AWS_DEPLOY_ROLE_ARN` | ARN de `github_actions_oidc_role_arn` |

CD-1 asume el rol mediante OIDC y no requiere claves persistentes. El usuario IAM `utttgo-dev-github-actions-deploy` se conserva como fallback hasta validar OIDC en producción; después deben revocarse sus claves y eliminarse el usuario mediante Terraform.

El repositorio es **público**, así que el `fetch` del despliegue no transporta credenciales. Si en el futuro pasa a privado, el documento acepta el token del job (`GITHUBTOKEN`, como cabecera extra de git, sin escribirlo en disco) o una deploy key de solo lectura instalada en la instancia.

> El build de la imagen ocurre en la propia instancia: con los CPU credits agotados de la t3.micro, `dotnet publish` tarda ≈ 30 min. CD‑1 sube su timeout a 75 min; construir la imagen en CI (ECR) es la mejora pendiente (INFRA-T21).

---

## Comandos útiles

```powershell
# Compilar en Release
dotnet build -c Release

# Verificar formato
dotnet format --verify-no-changes

# Aplicar formato
dotnet format

# Dependencias locales
docker compose up -d
docker compose ps
docker compose logs -f api

# Limpiar artefactos
dotnet clean
```

---

## Seguridad

- Los secretos se gestionan con variables de entorno locales (incluidas `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY` de Terraform) o el gestor del equipo; **no** se versionan.
- `.env`, certificados, credenciales de Firebase/AWS/Azure y estados de Terraform están excluidos por `.gitignore`.
- Los JWT se validan contra Supabase y se revocan por `jti` en Redis.
- Las URLs presignadas de S3 son de corta duración, de un solo objeto y se generan solo en el backend; el bucket es privado (Block Public Access).
- Toda imagen de producto pasa por Amazon Rekognition antes de publicarse.
- El rate limiting del catálogo público es distribuido y fail-closed.
- No se almacenan datos financieros: el pago es en efectivo presencial (BR-003).

Si detectas un secreto expuesto, repórtalo de inmediato y rótalo; no abras un issue público con el valor.

---

## Contribución

1. Trabaja sobre una rama descriptiva (`feat/...`, `fix/...`, `docs/...`).
2. Respeta el pipeline SDD: actualiza `spec.md` → `plan.md` → `task.md` antes del código.
3. Marca las tareas de `task.md` solo cuando su "Hecho cuando" se cumpla y las pruebas estén en verde.
4. Ejecuta `dotnet build -c Release`, `dotnet format --verify-no-changes` y `dotnet test` antes del PR.
5. Registra decisiones y pendientes en `memoria.md`.

---

## Licencia

Proyecto académico de la Universidad Tecnológica de Tula-Tepeji (UTTT). Licencia por definir por el equipo.
