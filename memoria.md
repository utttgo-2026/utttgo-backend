# memoria.md - Backend UTTT-GO

Registro vivo de decisiones, contexto y evidencia. No contiene secretos ni
credenciales.

## Decisiones vigentes

| ID | Decisión | Estado |
|---|---|---|
| DEC-001 | Compra directa individual; no existe carrito. | Resuelta |
| DEC-002 | El vendedor se autoactiva al completar su perfil de negocio. | Resuelta |
| DEC-003 | API-005: baja lógica `Deleted`, anonimización de perfil, `deletedUserRef` UUID aleatorio, bloqueo por pedidos activos, productos de vendedor no disponibles, outbox de purga Media/S3, revocación Redis y logout global de Supabase best-effort; no se usa service_role/Admin API. | Aprobada por el propietario 2026-11-22; suites locales verdes; evidencia S3 y consistencia compartida pendientes |
| DEC-005 | El chat se conserva durante el pedido y se purga dentro de tres días. | Resuelta técnicamente con índice TTL MongoDB sobre `orderMessages.createdAt`, `expireAfterSeconds=259200`; MongoDB ejecuta la purga con su monitor TTL (~60 s). |
| DEC-008 | El único pago es efectivo presencial. | Resuelta |
| DEC-009 | No existen menús ni horarios. | Resuelta |
| DEC-010 | La moderación previa de imágenes usa Amazon Rekognition. Las etiquetas con confianza igual o superior a `MODERATION_MIN_CONFIDENCE` rechazan; errores producen `ProcessingFailed`. | Resuelta |
| DEC-016 | Cada vendedor administra sus propios productos/publicaciones. | Resuelta funcionalmente |
| DEC-018 | La infraestructura objetivo es AWS `us-east-2`: una EC2 t3.micro, dos réplicas Compose detrás de Nginx, S3 privado, Redis local y Terraform. | Resuelta; costo final pendiente |
| DEC-019 | API-016 no se implementa; se aprueba `GET /api/v1/sellers/me`; Media pertenece a fase 05. | Resuelta |
| DEC-020 | El puerto 22 permanece cerrado; el despliegue usa SSM y el presupuesto usa variable externa. | Resuelta |
| DEC-021 | Los logs de la EC2 se publican con `awslogs` en CloudWatch. | Resuelta |
| DEC-024 | Refresh de sesión, recuperación por enlace y verificación de correo son responsabilidad de Supabase Auth/SDK; el backend no añade rutas equivalentes sin ficha aprobada. | Resuelta documentalmente 2026-12-02; evidencia operativa de la aplicación móvil pendiente |
| DEC-025 | Dos EC2 de la API: primaria `i-0394b36c6c435e08d` (`us-east-2b`, EIP `3.129.142.54`, Nginx/TLS, Redis, 2 réplicas) y secundaria `i-0c4781c714ac72be4` (`us-east-2a`, 1 réplica). Redis compartido por IP privada con contraseña; SG 6379/8080 solo entre nodos; CD por SSM en ambas. `t3.micro`. Supera DEC-018 en instancias y costo $0. | Resuelta en constitución v2.10 (propietario, 2026-12-10). **Aplicada y verificada en producción 2026-12-10**: PR #109 fusionado (`aef70bb`), CD run `48668253179` en verde, `/health` 200 público e interno, balanceo confirmado en access log. Ver `PROJECT_STATUS.md` § 4.3 |

## Estado de fase 05

- `mediaAssets` vive en MongoDB; S3 solo almacena objetos privados.
- El cliente recibe únicamente URLs presignadas generadas por el backend.
- La intención valida MIME, extensión y máximo `4_000_000` bytes.
- La confirmación verifica HEAD, obtiene los bytes desde staging y llama a
  Rekognition con la identidad AWS del entorno.
- Solo `Approved` puede asociarse a un producto; no existe fallback aprobador.
- `Rejected` elimina el objeto; fallos del proveedor dejan `ProcessingFailed`.
- El E2E local usa Mongo, Redis, LocalStack y un doble de Rekognition. No
  acredita permisos reales de AWS, privacidad del bucket ni llamadas externas.
- La rama actual es `feature/media-rekognition` en el worktree
  `C:\UTTT-Go\media-rekognition`; todavía no hay commit de esta migración.

## Evidencia previa

- `origin/main` está en `2049fbe` al iniciar esta migración.
- CD #175/run `44968803181` quedó verde antes de abrir esta rama.
- La sonda productiva verificada previamente fue `GET /health` HTTP 200 con
  MongoDB y Redis saludables.
- Las pruebas locales anteriores no son evidencia de IAM, S3 privado ni
  servicio de moderación real.

## Auditoría Orders 2026-11-23

- `origin/main` se actualizó a `9894adc`; la auditoría se realizó en la rama
  aislada `feature/orders-flow-verification`, sin cambios de producción.
- Orders ya cubre creación, listado del comprador, detalle, cancelación,
  transiciones del vendedor, token de entrega y confirmación de entrega.
- La persistencia usa `MongoOrderRepository`, índices de `orders` y
  `orderAuditLogs`, CAS por `status`/`version`, y DI resuelta en `Program.cs`.
- Redis aplica los límites `order-*` mediante `RedisOrdersRateLimitGate` con
  comportamiento fail-closed.
- Validación con Docker activo: build Release correcto con 0 errores; `format`
  correcto; unitarias 386/386, integración 292/292 y seguridad 159/159.
- El build emitió cuatro advertencias `CS8034` del analizador de
  `AWSSDK.Core`, bloqueado por la política de control de aplicaciones local;
  no es un error del código de Orders.

## Pendientes

- Actualización documental 2026-12-08: se añadió la guía móvil de Bedrock y se conciliaron las fichas de `product-description-ai` y `media-confirm`. Bedrock/Media se registran como implementados; la invocación de Bedrock con `us.amazon.nova-lite-v1:0` está verificada en vivo en producción: `POST https://3.129.142.54.nip.io/api/v1/products/generate-description` → HTTP 200 OK, `model` = `us.amazon.nova-lite-v1:0`, `generatedAt` = `2026-12-09T03:26:30.0011101Z` (evidencia aportada por el propietario; no reproducida por el agente). Se dejó constancia del uso de agentes de IA, incluido OpenCode, herramientas MCP/integraciones de apoyo, Terraform y AWS CLI para el proceso, la verificación operativa y la política `catalog-bedrock-description`. La aplicación productiva no ejecuta agentes autónomos internos.

- Revisión puntual previa a PR 2026-12-04: SDD 67 → 63 errores, solo
  cuatro criterios locales verificables de API-018; los estados históricos
  quedan intactos. API-040 mantiene garantía aprobada sin mutación parcial,
  aún no acreditada tras escritura; API-003 distingue `jti` ratificado del
  identificador real y el intento Supabase sin garantía; API-005 intenta
  Supabase dentro del lease. `docs/evaluation/EVIDENCE.md` separa 169
  originales/63 actuales; detalle en `docs/evaluation/sdd-validation-dic4.md`.
- Conciliación acotada 2026-12-04 tras API-005: validador SDD 94 → 67
  errores, API-003 14 → 0 y API-040 13 → 0; API-031/037/038 conservan
  cuatro DONE sin evidencia individual fechada cada una. El acta API-040
  del 2026-11-25 respalda APROBADA; el flujo Admin puede dejar efecto
  parcial antes de `503`, pendiente decisión de consistencia. API-003
  requiere resolver `jti` obligatorio frente a `session_id`/`jti`/hash.
  Detalle y otros bloqueos: `docs/evaluation/sdd-validation-dic4.md`.
- Continuación API-005 (2026-12-04, misma rama/corte): conciliados
  `spec.md`/`plan.md`/`task.md` con controlador, servicio, worker y pruebas
  presentes; validador 44 → 0 en API-005 y 138 → 94 global, aún rojo.
  Se preservan estados históricos; solo DEV-API005-01 tiene DONE con fecha
  y artefacto en control, los otros cierres quedan bloqueados por evidencia
  individual. Ratificación de fallback `iat`, BR-011/DEC-003 datos compartidos
  y destino de productos `Paused` quedan para el equipo; ver
  `docs/evaluation/sdd-validation-dic4.md`.
- Conciliación SDD de `eval/hardening-dic4` 2026-12-04, base `1c0a084`:
  `python scripts/validate-sdd-atomic.py` baja de 169 a 138 errores en 44
  fichas, sin nuevos errores; quedan divergencias de aprobación/evidencia y
  propuestas bloqueadas. `docs/evaluation/EVIDENCE.md` distingue 42 rutas/50
  operaciones en el snapshot y dos rutas OpenAPI operativas adicionales.
  Causas por ficha y decisiones pendientes: `docs/evaluation/sdd-validation-dic4.md`.
- Conciliación documental 2026-12-02: `media-confirm` y `media-get-asset`
  registran rutas funcionalmente comunicadas; `product-delete-proposal`
  permanece bloqueada y no autoriza código.
- El gate colectivo TASK-AUTH-007/008 y la autorización operativa por DEP siguen
  abiertos aunque SemVer, DEP y rollback ya tienen política documental.

## Alarmas CloudWatch y SNS 2026-12-02

- Terraform añade el topic SNS `${project}-${environment}-alerts` y una
  suscripción por email mediante la variable `alert_email`; AWS requiere que el
  destinatario confirme la suscripción.
- Se declararon alarmas para CPU EC2 sobre 80% durante cinco minutos y
  `StatusCheckFailed`, además de filtros y alarmas para 5xx, `elapsedMs >= 1000`,
  errores de FCM y errores de Redis/Mongo en el log group de la API.
- La EC2 actual no instala CloudWatch Agent: memoria y disco quedan pendientes,
  junto con su política IAM, bootstrap y alarmas `CWAgent`.
- `terraform fmt`, `terraform validate` y `terraform plan` pasaron con el plan
  ejecutado usando `alert_email=alerts@example.com`; no se ejecutó `terraform apply`.

## Preparación de backend Terraform S3 2026-12-02

- Se creó `infra/terraform/bootstrap/` con estado local independiente para
  provisionar el bucket S3 versionado, SSE-S3, Block Public Access y la tabla
  DynamoDB `LockID` con cifrado y billing bajo demanda.
- El stack principal ahora declara `backend "s3" {}` sin valores embebidos; el
  bucket, key, región, tabla y `encrypt=true` deben llegar por
  `-backend-config`.
- La migración quedó documentada en
  `docs/infra/terraform-state-migration.md`, incluyendo respaldo previo,
  `terraform init -migrate-state` y rollback. No se ejecutó la migración ni
  ningún `apply`.

## Preparación OIDC de CD-1 2026-12-02

- Por autorización explícita del propietario, DEC-023 sustituye como método objetivo las claves IAM persistentes por GitHub Actions OIDC; la constitución, AGENTS y documentación operativa fueron conciliadas a v2.8.
- Terraform declara `aws_iam_openid_connect_provider` para `token.actions.githubusercontent.com` y el rol `github_actions_deploy` con trust restringido a `utttgo-2026/utttgo-backend`, rama `main` y environment `production`.
- El rol solo permite `ssm:SendCommand` sobre `AWS-RunShellScript` y sobre instancias con tags `Project=utttgo`/`Environment=dev`, además de `GetCommandInvocation`, `DescribeInstances` y lectura del log group.
- CD-1 usa `aws-actions/configure-aws-credentials` con `vars.AWS_DEPLOY_ROLE_ARN` y `id-token: write`. El usuario IAM legacy y sus claves quedan conservados como fallback comentado hasta validar OIDC en producción; no se revocaron ni eliminaron.
- Terraform `fmt` y `validate` pasan. `actionlint` no está instalado en el entorno local, por lo que la validación del workflow queda pendiente de CI.

## Cierre de brechas de pruebas 2026-12-02

- Se añadieron pruebas identificables para Media: `MediaUploadUrlSecurityTests`,
  `MediaCompleteSecurityTests` y `MediaGetSecurityTests`. Cubren autenticación,
  propiedad, IDs manipulados, validación de MIME/extensión/tamaño y rate limit.
- Se añadió `DeviceTokenIntegrationTests` con MongoDB y Redis de Testcontainers:
  registro real, registro repetido idempotente, baja real y baja repetida.
  Media ya cuenta con el flujo E2E `MediaUploadCompleteIntegrationTests` sobre MongoDB,
  Redis y LocalStack S3.
- Se añadió `NotificationDeviceTokenSecurityTests` para 401, no filtrado de
  tokens ajenos/IDs manipulados y 429.
- Evidencia reproducible del 2026-12-02: unitarias `434/434`, integración
  `320/320` y seguridad `193/193`; comandos y conteos en
  `docs/evaluation/test-results.md`.

## API-041/API-042 2026-12-02

- Se ratificaron las fichas SDD para `PATCH /api/v1/admin/reviews/{reviewId}/moderation`
  y `GET /api/v1/admin/reports/weekly`. Reviews conserva la propiedad de su
  colección; Admin consume contratos aggregate-only.
- La moderación acepta `APPROVED`, `REJECTED` y `HIDDEN`, usa CAS por `version`,
  registra actor/fecha UTC en `reviewModerationAuditLogs` y limita mutaciones
  administrativas con Redis.
- El reporte usa ventana móvil UTC de siete días y agregaciones MongoDB
  server-side para pedidos, ingresos, productos más vendidos y reseñas nuevas;
  no carga colecciones completas ni expone PII.
- Se añadieron pruebas unitarias, de integración, seguridad y OpenAPI. Evidencia
  final: unitarias `437/437`, integración `324/324`, seguridad `198/198`.

## Catalog API-020/API-021/API-022 2026-12-02

- Se aprobaron e implementaron `POST`, `PATCH` y `DELETE` administrativos de
  categorías. El rol Admin se resuelve desde el perfil local; no se aceptan
  roles del cliente.
- `normalizedName` tiene índice único. POST devuelve `201`, PATCH `200` y
  DELETE `204` solo cuando no existen productos asociados; DELETE devuelve
  `409 CATEGORY_HAS_PRODUCTS` sin modificar productos.
- Cada escritura invalida la versión de caché de Catalog. El rate limit
  distribuido usa `admin-category-write` y es fail-closed.
- Evidencia local 2026-12-02: build Release sin advertencias, format correcto,
  unitarias `434/434`, integración `319/319`, seguridad `181/181`, snapshot
  OpenAPI actualizado y las tres fichas SDD validadas sin errores.

## Favorites API-032/API-033/API-034 2026-12-02

- Se implementaron `GET /api/v1/favorites`, `PUT /api/v1/favorites/{productId}`
  y `DELETE /api/v1/favorites/{productId}`. Favorites es dueño de la colección
  `favorites`; Catalog expone solo `IProductSummaryReader` para validar y
  proyectar datos ligeros.
- PUT usa upsert idempotente e índice único `userId_productId_unique`.
  DELETE usa `DeleteOne` con `userId + productId` y devuelve 204 aunque ya no
  exista. GET pagina y ordena por `createdAt`/`_id` descendente.
- Rate limits Redis: `favorite-read` y `favorite-write`; máximos de página en
  `Favorites:PageSizeMax`. No se acepta userId del cliente ni se modifica
  Catalog desde Favorites.
- Evidencia local 2026-12-02: unitarias `430/430`, integración `319/319`,
  seguridad `181/181`, snapshot OpenAPI actualizado y fichas SDD validadas.

## Notifications API-035/API-036 2026-12-02

- API-035 y API-036 quedaron ratificadas para implementación: `GET
  /api/v1/notifications` lista solo el `userId` autenticado con paginación,
  `unread` opcional y orden `createdAt`/`_id` descendente; PATCH devuelve 404
  uniforme para notificación inexistente o ajena y conserva el primer `readAt`.
- Notifications es dueño de la colección Mongo `notifications`; el índice
  compuesto es `userId_createdAt_desc`. El rate limit Redis usa la política
  `notification-read` y el máximo de página es configurable con
  `Notifications:PageSizeMax`.
- Se añadieron unitarias, integración MongoDB Testcontainers, seguridad de
  token/propiedad y snapshot OpenAPI. Suites locales: unitarias `427/427`,
  integración `317/317`, seguridad `177/177`.
- La persistencia de una entrada desde eventos de Orders/Chat sigue siendo
  responsabilidad del publicador de Notifications y no se inventó un nuevo
  endpoint de escritura; estos endpoints no envían FCM.

## Compresión de respuestas 2026-12-02

- La API registra Brotli y Gzip con `CompressionLevel.Fastest`, habilitados para
  HTTPS y limitados a `application/json`; `UseResponseCompression` corre antes
  de autorización y endpoints.
- ASP.NET Core es el único componente que comprime. Nginx conserva el enrutado
  y no aplica `gzip`, evitando doble compresión.
- La prueba de integración solicita `/openapi/v1.json` con `Accept-Encoding:
  gzip`, verifica `Content-Encoding: gzip` y valida que el JSON descomprimido
  supera 1 KB.
- Falta evidencia de la cabecera en un despliegue productivo; no se afirma por
  las pruebas locales.

## CORS y headers de seguridad 2026-12-02

- `ClientsPolicy` lee `Cors:AllowedOrigins`; la lista vacía por defecto deniega
  CORS y solo se permiten los métodos y headers del contrato aprobado.
- Un middleware común añade `nosniff`, `X-Frame-Options: DENY`, `no-referrer`,
  `Permissions-Policy`, CSP y `no-store` cuando la solicitud trae Bearer.
  `/openapi` tiene una CSP específica para Swagger UI desde `unpkg.com`.
- Kestrel desactiva `Server`; Nginx oculta `Server` y `X-Powered-By` upstream.
  Las pruebas de seguridad cubren `/health`, un endpoint API y un Origin no
  permitido. Falta evidencia en despliegue productivo.

## Aprobación API-040 2026-11-25

- API-040 queda aprobada explícitamente en `specs/bloque-2-funcionalidades/api-040-update-user-status/spec.md`.
- Contrato resuelto: cuerpo cerrado `Active`/`Suspended`; self-target `409 ADMIN_SELF_STATUS_CHANGE_FORBIDDEN`; suspensión idempotente `200`; objetivo inexistente `404 USER_NOT_FOUND`; inválido `400`; dependencias `503`.
- La suspensión actualiza el perfil local, revoca sesiones con `revoked:{session_id|jti|sha256}` y TTL hasta `exp`, elimina `deviceTokens` y pausa productos del vendedor. Reactivar solo activa el perfil y no reactiva productos.
- Login y sesión de cuenta suspendida quedan en `403 ACCOUNT_SUSPENDED` y `403 SESSION_ACCOUNT_SUSPENDED`. Auditoría Mongo sin PII en `adminUserStatusAuditLogs`; rate limit Redis `30/60` por administrador y fail-closed. No se usa `service_role`.
- La implementación real está presente en `src/UTTTGO.Api/Modules/Admin/` y `src/UTTTGO.Api/Modules/Identity/Infrastructure/RedisAccountSessionRevoker.cs`; el estado es implementado pendiente de verificación completa, sin afirmar evidencia de curl o tests aún no ejecutados.

## Implementación Chat API-037/API-038 2026-11-25

- Rama aislada `feature/chat-api-037-038`, creada desde `origin/main` `66fccdc`.
- Contrato ratificado para esta entrega: historial `page/pageSize` máximo 50; envío `{content}` sanitizado a 1..1000 caracteres; `Idempotency-Key` obligatorio; `404 ORDER_NOT_FOUND` para no participantes; `409 ORDER_CHAT_CLOSED` para pedidos terminales.
- Chat posee la colección Mongo `orderMessages`, índices de orden/idempotencia y consume `IOrderChatParticipantReader` de Orders; no lee colecciones ajenas. La autorización usa `IAuthenticatedLocalProfileReader`.
- SignalR y FCM de mensajes quedan como trabajo posterior. La purga de `orderMessages` se ejecuta mediante el índice TTL `createdAt_ttl_3d` (`expireAfterSeconds=259200`) creado por `ChatMongoIndexes`; MongoDB la procesa con su monitor TTL aproximadamente cada 60 segundos. La prueba `ChatMongoIndexesIntegrationTests` verifica la definición real del índice. Evidencia 2026-12-02: build sin advertencias, format correcto, unitarias `437/437`, integración `325/325` y seguridad `198/198`.

## Implementación Reviews 2026-11-23

- Autorización explícita del propietario para implementar API-030 y API-031 en
  `feature/reviews-api-030-031`, sin Favoritos ni API-041.
- Reviews posee `reviews`, su índice único por `orderId`, índices de lectura y
  métricas agregadas. API-030 consume `IDeliveredOrderReader` de Orders; no lee
  `orders` directamente.
- API-031 es público y limita por IP en Redis; sus respuestas no exponen
  `buyerUserId`, `orderId` ni PII. Sellers/Catalog reciben métricas mediante
  interfaces de lectura de Reviews.

## Spec FCM 2026-11-23

- Rama documental `docs/spec-fcm`: solo spec/plan/task; no código, IAM/SCP,
  Terraform ni credenciales.
- La propuesta cubre registro/baja de `deviceTokens`, eventos de Orders,
  `INotificationSender`, Firebase Admin SDK, outbox no bloqueante, reintentos
  acotados, limpieza `UNREGISTERED` y SSM Parameter Store.
- Implementación FCM fusionada en `main` por PR #58: `FirebaseAdmin 3.4.0`, tokens
  cifrados con Data Protection y hash SHA-256, endpoints de registro/baja,
  outbox Mongo y dispatcher con reintentos acotados. Orders publica después de
  persistir su cambio y no espera a FCM; fallos de push no revierten el pedido.
- La credencial se lee solo desde `FIREBASE_CREDENTIALS_JSON` o
  `FIREBASE_CREDENTIALS_PATH`; si falta, el sender registra un warning y queda
  desactivado. La propagación de la ruta y el montaje de solo lectura se revisan
  en la rama operativa independiente `ops/fcm-credentials`; no se registran
  valores de credencial.
- Evidencia local: build Release correcto con cuatro warnings `CS8034` del
  analizador AWS bloqueado por la política local; unitarias `391/391`, FCM
  unitarias `2/2`, integración FCM aislada `1/1` y seguridad FCM aislada `2/2`.
  Las suites completas de integración y seguridad quedaron pendientes en el
  corte anterior porque Docker Desktop no estaba disponible.
- API-035/036 y Chat permanecen fuera de alcance; las preguntas abiertas están
  en `specs/phase-06-notifications-push/spec.md`.

- DEC-003/API-005 fue aprobada el 2026-11-22. Los contratos mínimos `IActiveOrderReader`
  e `IAccountDeletionCatalog` ya están publicados; Reviews y mensajes quedan para
  sus fichas dueñas. API-005 persiste `mediaDeletionOutbox` mediante
  `IAccountDeletionMedia`; Media elimina el `ObjectKey` registrado y las rutas
  conocidas de staging/approved en S3, marca assets `Deleted` y reintenta también
  registros `Failed`. Las suites locales ya se ejecutaron con Docker disponible;
  falta una prueba dedicada del dispatcher contra doble/emulador S3 y evidencia
  externa no productiva.

## Robustecimiento API-005 2026-11-26

- Rama aislada `feat/account-deletion-hardening`, creada desde `origin/main` actualizado.
- Se añadió `accountDeletionOperations` en Identity con prueba hasheada, estado y etapa persistentes; el worker recupera `Pending` y `RequiresIntervention` después de reinicios.
- `DELETE /api/v1/users/me` exige `X-Account-Deletion-Id`, `X-Account-Deletion-Proof` y `auth_time` reciente (máximo 15 minutos). La consulta segura es `GET /api/v1/users/me/deletion/{operationId}` y no requiere reutilizar el JWT revocado.
- `DELETE /api/v1/users/me` conserva el bloqueo previo de pedidos `Pending`, `Accepted`, `InPreparation` y `Ready`; después de la anonimización CAS pausa publicaciones del vendedor y persiste una orden idempotente `ownerUserId + deletedUserRef` en `mediaDeletionOutbox`.
- Media es dueño de la purga: el dispatcher elimina objetos staging/approved de S3 con lease/reintentos y marca `mediaAssets` como `Deleted`. No se guardan access tokens ni credenciales.
- Supabase global logout continúa best-effort con el token actual; Redis revoca localmente de forma fail-closed. No se usa `service_role` ni Admin API.
- Build Release y Unit 415 pasan. Docker Engine quedó disponible después de la primera ejecución; Integration 308 y Security 172 pasan con Docker activo. Falta una prueba dedicada del dispatcher S3.
- El dispatcher conserva lease y reintentos sin límite fijo para evitar abandonar purgas tras ocho intentos; esto no sustituye una transacción compartida entre Identity, Orders y Catalog.

- Rama `feature/auth-logout` aprobada el 2026-11-21: implementa API-003 con `204`, `401` para token ausente/inválido/expirado/revocado, `503` si Redis falla, `jti` obligatorio, `SET NX` y TTL hasta `exp`; no implementa refresh token.

- Ejecutar build Release y las suites unitarias, integración y seguridad con
  Docker encendido antes de cualquier commit.
- Actualizar el snapshot OpenAPI y los ejemplos móviles del PATCH de producto.
- Preparar la rama independiente `infra/rekognition-lifecycle` desde `main`;
  solo ejecutar `fmt`, `validate` y `plan` sin aplicar infraestructura.
- Preparar `scripts/test-media-flow.ps1` sin ejecutarlo hasta autorización
  explícita.

## Conciliación de inventario 2026-11-24

- Rama documental: `docs/reconcile-status`, creada desde `origin/main`
  `e391223` (PR #56 ya fusionado en la referencia remota).
- El propietario confirmó que API-003 (logout), API-005 (eliminación de cuenta)
  y API-039 (listado admin) están fusionadas y desplegadas (PR #39, fix de
  Supabase y PR #46). La matriz corregida separa esa declaración de la
  evidencia reproducible disponible: API-003 y API-005 no tienen en este
  checkout SHA/run y sonda productiva individual; API-039 tiene sonda `401`
  productiva del 2026-11-08, pero falta `200` autenticado y cierre de AC-005.
- La matriz de cumplimiento del documento del proyecto queda en
  `PROJECT_STATUS.md` §0: FCM es la prioridad; logout, eliminación, CloudWatch,
  caché, rate limiting, versionamiento, script de BD e IaC tienen estado
  separado por local/producción/spec. Compresión de respuestas es un faltante
  explícito; paginación está cumplida en los contratos implementados.
- La implementación FCM y su paquete están fusionados en `main` por PR #58.
  API-035/036 permanecen fuera de alcance para esta entrega.
- Reviews, Favorites y Chat no son requisitos prioritarios del documento del
  proyecto; quedan después de la entrega salvo aprobación explícita. No se
  inicia trabajo de esas áreas por esta conciliación.

## Conciliación de producción 2026-11-25

- `origin/main` contiene el merge de PR #58 (`8d48ae9`); CD #241 lo dejó
  desplegado en la EC2.
- `GET /health` respondió `200` con MongoDB y Redis saludables.
- El OpenAPI productivo expone las rutas de registro/baja de `device-tokens` y
  las rutas de Reviews API-030/API-031.
- Esta evidencia confirma despliegue, salud y exposición contractual. No cierra
  pruebas productivas de login, logout, pedidos, device tokens, FCM ni Reviews,
  y ninguna de esas áreas se marca como 100% funcional por este corte.

## Hardening FCM 2026-11-25

- Rama `fix/fcm-hardening`, creada desde `origin/main` `041ee96`; no se usaron
  credenciales, IAM/SCP, Terraform ni despliegues.
- Orders resuelve `OwnerUserId` mediante `ISellerOrderProfiles`; si falta,
  registra warning sin PII y el pedido permanece creado.
- Se conserva `order.status.changed` para Ready: es el evento general de
  transición. La emisión `order.ready` y la emisión al regenerar delivery-token
  fueron eliminadas. Las claves son `eventType:orderId:status`.
- El outbox usa reclamo atómico Mongo con worker/lease, recuperación de leases,
  estados `Pending`, `Processing`, `Sent`/`Failed`, backoff y restricción única
  de idempotencia.
- Un token FCM activo se desactiva para cualquier propietario anterior antes de
  registrarse para el usuario actual; la prueba usa Mongo local de Docker.
- Commits de la rama: `ee99de4`, `d883929`, `4df32d7`, `ea0f14f`, `64c637d`,
  `6c6650a`, `f139848`, `f8c5e08`, `ef4743f`, `981e823`, `00b3a7f`.
- Evidencia: unitarias `397/397`, seguridad `164/164`, integración `300/300`
  excluyendo el snapshot OpenAPI. El snapshot completo aún difiere por un
  contrato previo de `PATCH /api/v1/users/me` (`200`/`204`), no por FCM.

## Cierre operativo y smoke 2026-11-26

- `origin/main` contiene PR #69 (Chat API-037/API-038) y PR #70 (API-005).
  El estado de producción se refrenda como **Activo**: `GET /health` `200 OK`
  con MongoDB y Redis `Healthy`.
- El inventario de entrega integrado comprende Auth, Perfil/Vendedor,
  Productos/Catálogo, Media S3/Rekognition, Pedidos, Reviews API-030/031,
  Suspensión API-040, Eliminación resiliente API-005 y Chat API-037/API-038.
- `scripts/smoke-prod.ps1` quedó limitado a login, `me`, catálogo, health y GET
  no mutante de `device-tokens`. Solo imprime nombre, código HTTP y tiempo; sus
  credenciales se leen de variables de entorno y no se ejecuta sin autorización
  y cuentas de prueba.
- Auditoría de secretos: no hubo referencias a `JWT_SECRET` ni
  `SUPABASE_JWT_SECRET` en `infra/ssm/` o `scripts/`. Los placeholders dummy de
  DAST/fuzz fueron retirados de `.github/workflows/ci-1.yml`; no se imprimieron
   valores sensibles.

## Hardening API-005 y concurrencia 2026-11-26

- Rama `fix/account-deletion-race-and-recovery`, basada en `origin/main`
  `a2674ae`; no hay commit ni PR de esta rama todavía.
- Se añadió `IAccountDeletionFence` con locks Redis ordenados por usuario y
  vendedor. API-005 y creación de pedidos revalidan identidad, estado y
  producto bajo el mismo fence.
- El fence espera hasta cinco segundos ante contención legítima para no
  convertir compras concurrentes en `503`; errores de Redis permanecen
  fail-closed. Los hosts de pruebas de endpoints inyectan un doble determinista.
- La recuperación de eliminación tolera expiración del JWT original; las
  operaciones `Processing` stale se pueden reclamar y el estado de purga Media
  queda consultable.
- Evidencia local final: build Release sin errores, format correcto, unitarias
  `417/417`, integración `309/309` y seguridad `172/172`.

## Harness local API-005 2026-11-27

- Se añadió `AccountDeletionJourneyTests` sobre MongoDB y Redis de
  Testcontainers, LocalStack S3 y `EndToEndHost`.
- `EndToEndAuthDoubles` ahora emite JWT HMAC efímeros con `auth_time`, `exp`,
  `iss`, `aud` y `jti`; valida firma/vida y consulta `revoked:{jti}` en Redis.
  No representa una integración real con Supabase, JWKS ni logout global.
- La suite cubre los seis escenarios API-005 solicitados, incluyendo headers,
  consulta por proof, recuperación stale y `mediaPurgeStatus`. La recuperación
  ejecuta el mismo pass del worker; el reinicio físico del proceso queda
  pendiente del host Kestrel con contenedores persistidos.
- Se documentó el procedimiento en `docs/api-005-local-staging.md`. El host
  Kestrel real vive en `tools/UtttGo.LocalStaging` y expone `0.0.0.0:5080`;
  el smoke test de `/health` respondió `200` y los contenedores etiquetados se
  limpiaron al terminar.
- Build Release y formato pasan sin errores. Docker Engine quedó disponible y
  una ejecución desde artefactos temporales antiguos alcanzó los seis casos:
  2 pasaron y 4 fallaron por defectos del propio harness, ya corregidos
  (proof distinto al consultar, `mediaId` no válido para Mongo y scope DI;
  los dos timeouts tenían la misma causa de proof). La recompilación posterior volvió a ser bloqueada por
  App Control al cargar el DLL de pruebas; por ello todavía no se declara
  evidencia verde de los seis escenarios corregidos.

## TLS fail-closed 2026-12-04

- Se actualizó la rama `eval/hardening-dic4` para que `setup.sh`,
  `infra/ssm/deploy.sh` y `scripts/tls/provision-tls.sh` detengan el stack si
  Certbot, `nginx -t`, la recarga o la sonda HTTPS fallan. Se eliminó el modo
  `SKIP_TLS` y el fallback que dejaba el API accesible solo por HTTP.
- Nginx conserva HTTP únicamente para el desafío ACME y redirige el resto con
  `301`; el virtual host HTTPS agrega HSTS por 31536000 segundos con
  `includeSubDomains`. El CD exige la variable de entorno GitHub
  `PRODUCTION_BASE_URL` y valida `https://<dominio>/health` con código `200`.
- Archivos: workflows/CD, scripts TLS/SSM/setup, configuración Nginx,
  `docker-compose.yml`, `docs/tls-fail-closed.md` y la ficha
  `specs/cross-cutting/infra-aws-free-tier/`.
- Riesgo pendiente: todavía falta ejecutar el siguiente despliegue autorizado
  y conservar evidencia de certificado, HSTS y smoke HTTPS en producción.

## Hardening CI fuzz/DAST 2026-12-03

- En `eval/hardening-dic4`, Schemathesis dejó de generar headers de transporte
  inválidos mediante restricciones OpenAPI para `Idempotency-Key` y headers de
  eliminación: ASCII imprimible, límites de longitud y proof mínimo de 32
  caracteres. Los checks de 5xx, content-type y esquema siguen bloqueando las
  requests HTTP válidas.
- ZAP quedó limitado a spider de un minuto, API scan de cinco minutos, dos
  hilos por host y cuatro minutos de active scan; `-I` solo evita que avisos
  informativos hagan fallar el comando, sin cambiar el umbral High/Critical.
- Evidencia local: build Release, formato, unitarias `437/437`, integración
  `325/325` y seguridad `198/198`. El CI posterior debe confirmar fuzz y DAST.

## Hardening DevSecOps puntual 2026-12-04

- Gitleaks ahora archiva `HEAD` antes de escanear cuando no existe
  `origin/main`; el fallback ya no puede analizar una carpeta vacía.
- CI valida Terraform solo cuando cambia `infra/terraform`, incluyendo el
  módulo raíz y `bootstrap`; el quality gate exige también ese job. CD ya no
  admite ejecución manual sin un CI-1 exitoso sobre `main`.
- El trust OIDC se restringe al repositorio y al GitHub Environment
  `production`; la rama `main` queda exigida por el gate `workflow_run` y por
  las reglas del Environment, que deben mantenerse configuradas en GitHub.
- `POST /api/v1/auth/refresh` usa rate limiting Redis por IP y falla cerrado
  con `503` si Redis no está disponible; se agregó prueba de `429`.
- El chequeo global de índices MongoDB falla al arrancar si falta la URI o si
  faltan índices críticos. Las fábricas locales excluyen ese hosted service
  porque usan dobles y no deben depender de MongoDB.
- Kestrel y Nginx limitan cuerpo a 1 MiB, headers a 32 KiB y línea de petición
  a 8 KiB; se conservan los headers de seguridad existentes.
- Evidencia local posterior: build Release y formato correctos; Terraform
  `fmt/validate` raíz y bootstrap correctos; unitarias `440/440`, integración
  `329/329` y seguridad `199/199`. No se ejecutó `terraform apply` ni se
  modificó infraestructura real.

## CD-1: fallback autorizado 2026-12-05

Ante la ausencia del rol OIDC en la cuenta de destino, el job `deploy` usa los
dos secrets AWS del environment `production`. Solo `build_image` conserva
`id-token: write` para Cosign. La autenticación se comprobará en el próximo CD.

## CI-1 #328

El runner necesita instalar Terraform antes de validar la IaC. El contrato
OpenAPI de refresh incluye `429` por cuota agotada. `RefreshQuotaTests` prueba
la partición por IP, `Retry-After` y la selección de políticas con Redis local.

CI #330 (API-039): el token ficticio `jwt` podía coincidir con letras del
`correlationId`. La prueba usa un marcador con puntos y sigue comprobando que
el token enviado no aparezca en ninguna parte de la respuesta.

CD #325: el pull terminó y Compose informó dos API no saludables antes de
arrancar Nginx. Producción exige `MONGODB_URI` antes de recrear el stack,
concede 90 s de gracia para el arranque y muestra solo estado, salud y código
de salida si Compose falla. La causa en EC2 requiere evidencia del proceso.

CD de `c698c22`: la evidencia de CloudWatch confirmó un conflicto de nombre en
`accountDeletionOperations.recovery_queue`. Se conserva el índice histórico
`Status, CreatedAt` y se crea `recovery_queue_v2` para `Status, UpdatedAt,
CreatedAt`; si la definición actual ya usa el nombre anterior, se reutiliza.

CD de `b8d552b`, API-020: creación y verificación final aceptan el índice
histórico de nombre normalizado solo con la misma definición única. En MongoDB
7 local, dos inicializadores concurrentes y el verificador pasaron con base
nueva e índice equivalente; las definiciones incompatibles detuvieron ambos.

## Guía para repetir un despliegue (CD #325–331, 2026-12-06 UTC)

- **Git:** después de fusionar un PR, otro push a su rama no actualiza `main`.
  Un reintento de CD reutiliza el SHA original, aunque cambie el digest del build.
  Abrir un PR nuevo, revisar y fusionar; esperar CI verde del push a `main` y
  comprobar el SHA del nuevo CD antes de interpretar sus logs.
- **AWS/CD:** según el propietario, la cuenta `773138022823` tiene la SCP
  restrictiva `p-d6albrwg` y no utiliza un rol GitHub OIDC para desplegar.
  El job `deploy` usa los secrets `AWS_ACCESS_KEY_ID` y `AWS_SECRET_ACCESS_KEY`
  del environment `production`: mismo par activo, sin espacios, comillas ni
  saltos de línea. No registrar sus valores. Un error de firma ocurre antes de
  SSM; si la imagen ya se descargó, diagnosticar el proceso, no las credenciales.
- **Arranque:** exigir `MONGODB_URI`, índices críticos y dos réplicas sanas.
  `exit: 0` durante un reinicio es una instantánea, no un arranque exitoso.
  El aviso de Firebase desactiva FCM; Redis sano tampoco acredita la API.
  Buscar la primera excepción del inicializador en la ventana UTC del run.
  PR #85: `recovery_queue` tenía dos definiciones. PR #86: `categories` tenía
  un alias histórico. Comparar claves ordenadas, unicidad, filtros y collation;
  nunca borrar índices automáticamente ni relajar la comprobación.
- **CD #331, `6fba8af`, 01:38–01:41 UTC:** la evidencia del run identifica
  `MongoCommandException` en `ChatMongoIndexes`: `orderMessages` ya tiene el
  índice `orderId_1_authorId_1_idempotencyKey_1` bajo otro nombre. El arranque
  y el verificador final ahora aceptan ese alias solo si es equivalente al
  índice compuesto único. Comprobar también TTL, 2/2 sanas y HTTPS 200 en el
  siguiente CD; este diagnóstico no acredita que producción esté recuperada.

## Guía rápida de incidentes CI/CD y cierre del CD #333

Empezar por el **primer paso que falló**, su SHA y su ventana UTC. Un error
posterior en `quality-gate`, `test_summary.py` o la recopilación de evidencia
puede ser consecuencia del primero.

| Señal | Dónde revisar y cómo resolver |
|---|---|
| Trivy termina con `exit 1` y dice `Building SARIF report with all severities` | En `ci-1.yml`, usar `limit-severities-for-sarif: true` junto a `severity: CRITICAL,HIGH`. Si vuelve a fallar, revisar los hallazgos del SARIF del mismo run e imagen antes de atribuirlo al filtro. |
| `terraform: command not found` (127) | Instalar la CLI en el runner antes de `fmt -check` y `validate`. Inicializar con `-backend=false`; validar los módulos raíz y `bootstrap`. |
| Schemathesis: `Undocumented HTTP status code` en refresh | Si la respuesta es `400` por validación o `429` por cuota, cotejar los `ProducesResponseType` del controlador y regenerar el snapshot OpenAPI. Mantener el rate limit y el check de conformidad activos. |
| Mutación bajo el umbral o prueba de seguridad intermitente | Para Stryker, revisar los mutantes supervivientes y probar el comportamiento omitido (p. ej., cuotas por IP con Redis). En CI #330, `jwt` coincidió con parte del `correlationId`: usar un marcador ficticio con puntos y seguir comprobando todo el cuerpo. |
| `Could not load credentials` o firma AWS incorrecta | Verificar primero qué versión del workflow se ejecutó. El anterior esperaba `vars.AWS_DEPLOY_ROLE_ARN`; el vigente lee el par de secrets del environment `production`. Si AWS rechaza la firma, el responsable comprueba el par en su fuente autorizada sin mostrarlo. |
| Compose: `dependency failed to start`, API en `restarting` | Consultar la primera excepción de la API en `/utttgo/api/dev` durante ese intento. Comprobar presencia de `MONGODB_URI` sin volcar el entorno. Si falla `createIndexes`, identificar colección, claves, opciones y nombre: ver los casos `recovery_queue`, `categories` y `orderMessages` arriba. Aumentar la espera no corrige una definición incompatible. |
| `Falta la variable de entorno de GitHub production: PRODUCTION_BASE_URL` | En **Settings → Environments → production → Environment variables**, definir `PRODUCTION_BASE_URL` como **variable**, con `https://3.129.142.54.nip.io` o el dominio HTTPS vigente de `TLS_DOMAIN`. No añadir `/health` ni `/api/v1`: el workflow construye la ruta del smoke test. |

**Cuándo reintentar:** si solo se corrigió una variable del environment y el SHA
ya es el correcto, usar **Re-run failed jobs**. Si cambió código, Compose o el
workflow, se necesita un nuevo CD del SHA corregido en `main`.

**Cierre verificado:** el [CD #333, intento 4](https://github.com/utttgo-2026/utttgo-backend/actions/runs/47597552815/attempts/4)
terminó en `success` para `d1fc5b1`. Para un incidente nuevo, confirmar otra
vez el digest esperado, las dos réplicas sanas y el `200` de `GET /health` por HTTPS.

Primer lote de endpoints: `docs/traceability.md` vincula siete operaciones con
sus casos de éxito y rechazo. Categorías Admin se verificó por HTTP contra
MongoDB/Redis locales; refresh inválido y consulta de baja con prueba ajena
tienen aserciones explícitas. Resultado local: 440 unitarias, 345 de integración
y 199 de seguridad aprobadas. La ficha de refresh frente a DEC-024 sigue abierta.

El equipo confirmó que Expo Go consume solo la API. La propuesta y el criterio
E2E de dos renovaciones y logout están en `docs/traceability.md`. La suite
verde acredita el contrato actual, no la rotación propuesta ni el logout global.

Actualización posterior: el propietario aprobó la excepción móvil de DEC-024.
Login y refresh entregan el par del proveedor con no-store; Redis reserva un
solo uso y confirma por generación, con límites de 30/7 días. Logout usa
scope local en Supabase tras cerrar Redis. Las sesiones de formato anterior
requieren nuevo login. Desplegar las réplicas de la misma versión de Identity.

Cierre del flujo móvil (2026-12-06): PR #88 y PR #89 fusionados; con PR #90
(este documento) `main` avanzó a `c831754`, mientras el código desplegado sigue
siendo `3f18153`. CD sobre `3f18153` en `success`, 2/2 réplicas sanas y
`GET /health` HTTPS `200`. El OpenAPI productivo expone `refreshToken` y
`sessionId` como campos obligatorios de `LoginResponse`, por lo que el contrato
ya está vivo. Las sesiones emitidas antes del despliegue no rotan: si la app
recibe `401` al renovar debe limpiar credenciales y volver al login. La
validación E2E con Expo Go real (login, dos renovaciones, logout, `401`) queda
pendiente del cliente.

## Cierre de huecos de pruebas de seguridad (2026-12-06)

- Se añadieron `AdminCategorySecurityTests`, `SellerOrdersSecurityTests` y
  `RefreshSecurityTests`. Cubren 401 sin sesión, 403 por rol/estado, 429 por
  cuota, 503 fail-closed cuando Redis/sesión fallan, validación temprana sin
  escrituras, aislamiento por propietario y no exposición de tokens.
- Con ellas los 50 endpoints funcionales tienen prueba de seguridad directa;
  antes faltaban las tres operaciones de `admin/categories`,
  `GET /sellers/me/orders` y una prueba dedicada de refresh.
- Evidencia Release: build sin errores, `dotnet format` sin diferencias,
  unitarias `439/439`, integración `351/351` y seguridad `230/230`.
- Se creó `docs/backend-analysis-2026-12-06.md` con el análisis de 34 puntos.
  Allí se registra que **no se usa CDN**: las imágenes viven en S3 privado y se
  sirven con URLs presignadas + Rekognition; no es necesario para el MVP y una
  CDN futura exigiría cuidar permisos y caché sobre el bucket privado.
- No se modificó código de producción, contratos, infraestructura ni middleware;
  el cambio quedó acotado a `tests/` y `docs/`.

## Bedrock: cambio a Amazon Nova Lite (2026-12-08)

- **Motivo:** `us.anthropic.claude-haiku-4-5-20251001-v1:0` falla en producción con `ResourceNotFoundException: Model use case details have not been submitted for this account` (formulario de Anthropic pendiente). Los modelos nativos de Amazon no lo requieren.
- **Decisión:** `us.amazon.nova-lite-v1:0` (perfil cross-region ACTIVE en `us-east-2`, verificado con AWS CLI con la sesión ya configurada, sin credenciales nuevas). Alternativas ACTIVE probadas: `us.amazon.nova-2-lite-v1:0` y `us.amazon.nova-micro-v1:0`.
- **Contrato de API:** sin cambios (`suggestedDescription`, `model`, `generatedAt`, tonos `friendly|neutral|concise`). Cambia solo el esquema de InvokeModel del adaptador (`messages-v1`, `inferenceConfig.max_new_tokens`, respuesta `output.message.content[].text`).
- **Pendiente del propietario:** `terraform apply` para limitar la política `catalog-bedrock-description` a Nova Lite. La política viva ya permite `InvokeModel` sobre `foundation-model/*` e `inference-profile/*`, así que Nova Lite ya está autorizado; el apply solo reduce el alcance. Invocación real verificada en vivo (ver la sección de Bedrock en PROJECT_STATUS.md).
- **Modelo en producción:** `Program.cs` lee `BEDROCK_MODEL_ID` del entorno y, si no existe, usa `appsettings.json` (Nova Lite tras el PR #100). `docker-compose.yml` no pasa variables `BEDROCK_*` al contenedor y no tiene `env_file`. El error de Haiku proviene de la imagen desplegada antes del cambio.
- **Riesgo:** si se añade `BEDROCK_MODEL_ID=us.anthropic...` al `.env` del servidor o al compose, la API volverá a llamar a Haiku y fallará mientras no se apruebe el caso de uso de Anthropic.
- **Error a evitar:** no usar IDs de Anthropic en Bedrock sin confirmar que la cuenta tiene el caso de uso aprobado.

## Bandeja de notificaciones: persistencia (2026-12-09)

- **Antes:** nada escribía en la colección `notifications`; la bandeja solo leía y los tests la sembraban a mano. Outbox solo enviaba FCM.
- **Ahora:** el dispatcher de Outbox guarda un aviso de comprador para `Accepted`, `InPreparation` y `Ready` antes del trabajo de FCM. Falla de FCM o ausencia de tokens no impiden el aviso. Claves `:seller` se descartan.
- **Idempotencia:** upsert por `(userId, eventId)` con índice único parcial; `E11000` se trata como éxito.
- **Rutas nuevas:** `GET /api/v1/notifications/unread-count` y `POST /api/v1/notifications/read-all`. `AGENTS.md` exige ficha aprobada; la ficha `specs/bloque-2-funcionalidades/notifications-inbox/spec.md` fue aprobada por el propietario el 2026-12-09.
- **Contrato ampliado:** `unreadCount` en el listado; `eventId`, `orderId`, `orderStatus`, `isRead` en cada aviso. Campos existentes sin cambio.
- **Pendiente:** retención del historial (sin TTL), avisos de `Delivered`, aprobación de la ficha.
- **Error a evitar:** Orders no debe escribir en `notifications`; la persistencia vive en el dispatcher de Notifications.

## Moderación de texto con Amazon Bedrock Guardrails (2026-12-09)

- **Qué:** antes de guardar o devolver, se revisan `name`, `description` e `ingredients[i]` de productos; `storeName` y `description` de vendedores; entrada y salida de `generate-description`. Un `ApplyGuardrail` por campo y variante (original y normalizada).
- **Por qué normalizar:** el guardrail evalúa el texto tal como llega; el leetspeak y los separadores (`p3nd3j0`, `p.e.n.d.e.j.o`) lo evadían. La variante normalizada amplía la detección sin alterar lo guardado.
- **Fail-closed:** timeout, error de AWS o `BEDROCK_GUARDRAIL_ID` vacío → `503 TEXT_MODERATION_UNAVAILABLE`. Nada se publica sin revisar.
- **Contrato:** `422 CONTENT_MODERATION_REJECTED` con `rejectedFields` (siempre presente en esos 422, `[]` si no es rechazo de texto). Se unificó el 422 de producto en `ContentModerationError`; el snapshot OpenAPI y la prueba de contrato se actualizaron a propósito.
- **Terraform:** `aws_bedrock_guardrail`, `aws_bedrock_guardrail_version` e IAM `bedrock:ApplyGuardrail` sobre el **ARN exacto** del guardrail (más restrictivo que `guardrail/*`). Validado con `fmt` y `validate`; **no aplicado**.
- **Pendiente del propietario:** `terraform apply`, revisar la lista de palabras y los niveles de filtro, y fijar `BEDROCK_GUARDRAIL_VERSION` a una versión publicada. Sin `BEDROCK_GUARDRAIL_ID` en el servidor, publicar productos y perfiles responde `503`.
- **No verificado:** el comportamiento real del guardrail (filtros, lista, falsos positivos) no se ha probado contra AWS. Las pruebas usan un doble de `IGuardrailClient`.
- **Hallazgo previo, no corregido aquí:** `docker-compose.yml` no pasaba `BEDROCK_MODEL_ID` al contenedor. Las variables `BEDROCK_GUARDRAIL_*` sí se pasan ahora.

## Guardrail de moderación desplegado (2026-12-09)

- **Creado en AWS (us-east-2):** guardrail `utttgo-text-moderation`, id `7crt5ebh3bds`, versión publicada `1`. Permiso `catalog-bedrock-text-moderation` sobre el ARN exacto del guardrail, en `utttgo-dev-ec2-role`.
- **Apply acotado con `-target`:** solo los 3 recursos del guardrail y su permiso IAM. El plan completo también proponía crear OIDC de GitHub, SNS con suscripción de correo, alarmas CloudWatch y una política `catalog-bedrock-description` que ya existía en AWS. Nada de eso se aplicó; queda pendiente de aprobación explícita.
- **Estado de Terraform:** el estado vive en el archivo local `infra/terraform/terraform.tfstate` (serial actualizado). No hay bucket de estado remoto ni tabla de locks en la cuenta; `backend "s3" {}` nunca se migró. Un `plan` completo sin `-target` no es seguro hasta reconciliar estado y cuenta.
- **Hallazgo:** el guardrail no detecta leetspeak ni separadores (`p3nd3j0`, `P.E.N.D.E.J.O` → `NONE`). La detección depende de la variante normalizada que envía la app (`pendejo` → `GUARDRAIL_INTERVENED`).
- **Comida mexicana probada con ApplyGuardrail:** pollo, huevos, chile, chorizo, tacos de lengua y tacos de pastor con piña → `NONE`.
- **EC2:** `BEDROCK_GUARDRAIL_ID`, `BEDROCK_GUARDRAIL_VERSION` y `BEDROCK_GUARDRAIL_TIMEOUT_SECONDS` escritas en `/opt/utttgo/.env` vía SSM. Las imágenes actuales no leen estas variables; hacen falta la imagen nueva y un `docker compose up` del despliegue.
- **Observación:** `/opt/utttgo/.env` tiene modo `664` (legible por grupo). Conviene restringirlo a `600`.

## Resto del plan Terraform aplicado (2026-12-09)

- **Creado:** OIDC de GitHub (`token.actions.githubusercontent.com`), rol `utttgo-dev-github-actions-oidc` con su política, tópico SNS `utttgo-dev-alerts`, 6 alarmas CloudWatch, 4 filtros de métrica.
- **Actualizado:** documento SSM `utttgo-dev-deploy` (versión 10) alineado con `infra/ssm/deploy.sh` del repo, incluida la lógica de credenciales Firebase que antes no estaba en la cuenta.
- **Política `catalog-bedrock-description`:** ahora limitada a los ARN exactos de Nova Lite (antes comodines). Se aplicó la definición del repo.
- **Pendiente:** la suscripción por correo del tópico (`aws_sns_topic_subscription.alert_email`) no se creó porque falta el correo de alertas. Sin ella las alarmas no notifican a nadie.
- **Estado:** `infra/terraform/terraform.tfstate` local, serial 89. Sigue siendo la única fuente de estado; no hay backend remoto.

## Suscripción de alertas creada (2026-12-09)

- Suscripción de correo al tópico `utttgo-dev-alerts` creada con el buzón de `budget_alert_email`. Estado: **Confirmed** (verificado en AWS el 2026-12-09; ARN de suscripción definitivo).

## Moderación de texto desplegada y verificada (2026-12-09)

- PR #103 fusionado en `main` (commit `023efad`). Las notas anteriores de «no verificado» y «no desplegado» quedan superadas por esta entrada.
- Producción: `/openapi/v1.json` incluye `ContentModerationError`; las dos réplicas tienen `BEDROCK_GUARDRAIL_ID=7crt5ebh3bds`, versión `1` y timeout `5`.
- Sin token de vendedor no se ha ejecutado un rechazo real end-to-end en producción; las pruebas de rechazo siguen siendo de integración.
- **Verificación en vivo (2026-12-09):** `generate-description` en producción con cuenta de vendedor del propietario. Aprobado (comida legítima) → `200` con `suggestedDescription`; rechazo por leetspeak en `ingredients[1]` → `422` `CONTENT_MODERATION_REJECTED` con `rejectedFields`; rechazo por separadores en `name` → `422` con `rejectedFields: [{"field":"name"}]`. No se probó el `503`. Nada se persistió.
- **Incidente de credenciales (2026-12-09):** un token de sesión de otra cuenta se pegó en el chat durante la verificación. No se usó para pruebas; debe revocarse. Ninguna credencial quedó en el repositorio.

## Reseñas con moderación de texto y "Mis reseñas" (2026-12-09)

- Rama `feat/reviews-bedrock-moderation` desde `origin/main` (`2e42129`). Auditoría: creación (API-030), listado público con promedio, total y distribución (API-031) y moderación admin (API-041) ya existían.
- **Añadido:** comentario moderado con `ITextModerationService` (Bedrock Guardrails) antes de guardar. Rechazo `422 CONTENT_MODERATION_REJECTED` con `rejectedFields: [{field:"comment"}]`; fallo del guardrail `503 TEXT_MODERATION_UNAVAILABLE` (fail-closed, nada se guarda). Orden: auth → cuenta → rate limit → pedido entregado → duplicado → moderación → insertar.
- **Corregido:** el listado público y los promedios incluían reseñas ocultas o rechazadas por admin. Ahora solo cuentan `moderationStatus = APPROVED` (filtro en Mongo, antes de paginar). Índice nuevo `sellerId_status_createdAt_id`.
- **Añadido:** `GET /api/v1/sellers/me/reviews` ("Mis reseñas"). Ruta nueva: ficha `specs/bloque-2-funcionalidades/seller-own-reviews/`; pendiente confirmación formal del propietario.
- **No añadido (sin contrato aprobado):** edición de reseñas por el comprador y filtro por estrellas en el listado. Quedan documentados como fuera de alcance de la app.
- **Riesgo abierto:** que Bedrock acepte críticas negativas legítimas depende de la configuración del guardrail en AWS; los tests usan `GuardrailStub` y no lo verifican.
- **Pruebas:** unitarias 498/498; seguridad y integración con Testcontainers no corren sin Docker en esta máquina (fallo de conexión al motor). Las pruebas de reseñas de integración y seguridad que no usan contenedores pasan.
- **Lección:** `ReviewsEndpointTests` usaba `WebApplicationFactory` plano, que resuelve el cliente real de Bedrock. Toda factory que cree reseñas con comentario debe sustituir `IGuardrailClient`.

## Aprobación de "Mis reseñas", hasReview y métricas de moderación (2026-12-09)

- Ficha `specs/bloque-2-funcionalidades/seller-own-reviews/` **APROBADA** por el propietario el 2026-12-09.
- **`hasReview` en pedidos del comprador:** `GET /api/v1/orders/mine` (la ruta real del listado; no existe `GET /api/v1/orders`) y `GET /api/v1/orders/{orderId}`. Orders usa el contrato `IOrderReviewStatusReader`, que implementa Reviews con una consulta `$in` sobre el índice único de `orderId`; no lee la colección `reviews`. Cualquier estado de moderación cuenta. `POST /orders` devuelve `hasReview: false` (campo añadido al `OrderResponse` compartido; el contrato de creación cambia de forma aditiva).
- **Métricas:** `averageRating` y `totalReviews` no están guardados en `sellers` ni en `products`. Se calculan en cada lectura desde `reviews` filtrando `APPROVED`, así que la moderación ya se refleja en vendedor y detalle de producto. La única copia que puede quedar desfasada es la caché Redis del listado de productos (TTL 60 s), que incluye `ratingAverage`. Corrección: `ModerateReviewService` y `CreateReviewService` invalidan esa caché tras cada cambio con éxito.
- **Pruebas:** unitarias 504/504. Integración y seguridad: solo fallan los tests que requieren Docker (56 y 18, igual que antes del cambio).
- **Snapshot OpenAPI** regenerado: `/orders/mine` pasa a `BuyerOrderListResponse` y `OrderResponse` añade `hasReview`.

## Cierre documental del backend: ficha de "Mis productos" (2026-12-09)

- Rama `docs/close-backend-specs` desde `origin/main` (`c344786`). Solo documentación: ningún archivo de código fuente, OpenAPI ni configuración cambia.
- **Añadido:** ficha `specs/bloque-2-funcionalidades/seller-own-products/` (APROBADA por el propietario, 2026-12-09) para `GET /api/v1/sellers/me/products`. La ruta no figura en el inventario de 42 fichas; se documenta como ruta adicional según AGENTS.md §4.
- **Comportamiento documentado tal como está en el código:** excluye solo productos `Deleted` (incluye `Paused`); orden `createdAt` descendente; usa el gate de **escritura** `catalog-write`, no uno de lectura (decisión abierta en la ficha).
- **Pendiente:** escenario SP-05 (validación de `page`/`pageSize`) sin prueba dedicada; verificación con MongoDB real en CI sin ejecutar.
- **Cifras de pruebas:** la cifra de 498 unitarias corresponde al PR de reseñas, no al estado actual. La última ejecución local registrada (2026-12-09, tras el cambio de hasReview) fue 504/504. El total de 1.020 (439 unitarias + 351 integración + 230 seguridad) es el corte del 2026-12-06 con Docker; no se ha recalculado desde entonces.
- **Fuera de alcance de esta rama:** `docs/evaluation/EVIDENCE.md` (línea 88) sigue diciendo que no hay ficha para esta ruta; debe actualizarse en otra rama.

## Recuperación de contraseña por correo (2026-12-10)

- Rama `feat/password-recovery` desde `origin/main` (`b594e9f`). Cambio **aditivo**: 0 líneas eliminadas en código y snapshot; no se modifica login, register, logout, refresh, me ni `SupabaseAuthClient`.
- **Ficha** `specs/bloque-2-funcionalidades/password-recovery/` **APROBADA por autorización explícita del propietario el 2026-12-10**, para esta entrega con plazo de horas. No pasó revisión formal del equipo; confirmar.
- **Añadido:** `POST /api/v1/auth/forgot-password` (siempre `200` con mensaje genérico si no hay límite ni fallo; `429`/`503` fail-closed) y `POST /api/v1/auth/reset-password` (`200`, `400 WEAK_PASSWORD`/`VALIDATION_ERROR`, `401 INVALID_RESET_TOKEN`, `429`, `503`).
- **Decisión:** cliente Supabase propio (`SupabasePasswordRecoveryClient`) para `recover` y `user`, en lugar de reutilizar `SupabaseAuthClient` (su `Endpoint` es privado y la regla de no tocar código existente lo impide).
- **Decisión:** tras un reset exitoso se llama al logout global de Supabase con el mismo token (adaptador existente `ISupabaseSessionRevoker`), best-effort. Pendiente confirmar que cerrar las demás sesiones es lo deseado.
- **Hallazgo:** `RegisterRequestValidator` **no tiene reglas de complejidad** (solo `NotEmpty`). La complejidad la aplica Supabase (`weak_password`). El reset sigue la misma regla y no se "reutiliza" un validador de complejidad que no existe.
- **Configuración:** `SUPABASE_PASSWORD_RESET_REDIRECT_URL` vacía por defecto (Site URL de Supabase), añadida a `.env.example`. `docker-compose` no la lista explícitamente; sin ella el arranque no falla.
- **Rate limit:** políticas nuevas `AuthRecoveryIp` (10/900 s) y `AuthRecoveryEmail` (3/900 s) en `RateLimitingOptions` y `appsettings.json`. `RedisRateLimiter` lanza si una política falta, así que la configuración es obligatoria.
- **Snapshot OpenAPI** regenerado (`UTTTGO_WRITE_OPENAPI_SNAPSHOT=1`): 95 adiciones, 0 eliminaciones.
- **Pruebas:** unitarias 538/538 (34 de recuperación). Integración: 20 de recuperación pasan; la suite completa tiene 57 fallos, todos Testcontainers/Docker, entre ellos la nueva `PasswordRecoveryRateLimitTests`. Seguridad: 225 pasan; 18 fallos Docker (igual que la línea base).
- **Pendiente:** verificación contra Supabase real (staging, correo real), deep link del correo (documentado en guía §11, no implementado), y decisiones abiertas de la ficha.
- **Riesgo:** el tiempo de respuesta puede revelar la existencia de la cuenta (Supabase envía correo solo a cuentas reales). Mismo cuerpo HTTP, timing no mitigado.
- **Lección:** `RegistrationRequestSizeFilter` devuelve `413 REQUEST_TOO_LARGE`; `[RequestSizeLimit]` a secas produce `400 INVALID_REQUEST` del manejador global. Reutilizar el filtro existente da el contrato correcto.

## Multi-EC2 aplicado y verificado (DEC-025, 2026-12-10)

- Terraform aplicado con plan revisado: `3 to add, 3 to change, 0 to destroy`. La primaria solo ganó el tag `Role`; no se recreó. Estado local; backend `local` temporal, ya borrado. Copia del estado: `infra/terraform/terraform.tfstate.bak-manual` (local, ignorado por Git).
- Zonas: la primaria real está en `us-east-2b` (el diseño inicial la asumió en 2a). La secundaria se puso en `us-east-2a`. Corregido en `variables.tf` y en la documentación (commit `7fb26c3`).
- `.env` configurados por SSM: primaria con `REDIS_PASSWORD`, `REDIS_BIND_IP`, `NODE_ROLE=primary` y `SECONDARY_API_UPSTREAM`; secundaria con credenciales base copiadas de la primaria más `NODE_ROLE=secondary`, `NODE_BIND_IP`, `REDIS_PRIVATE_HOST` y la misma contraseña. Permisos 600. El secreto transitó por parámetros de SSM, que quedan en su historial de comandos.
- La secundaria clonó el repo antes de escribir su `.env`, porque `deploy.sh` no clona sobre un directorio con archivos.
- PR #109 fusionado. CD run `48668253179` en verde: primaria 2/2 réplicas sanas, secundaria 1/1; ambas en `aef70bb`.
- Verificado: `/health` público 200 con MongoDB y Redis Healthy; `/health` interno de la secundaria 200; Redis rechaza conexión sin credenciales (`NOAUTH`); Nginx reparte entre la secundaria y las réplicas locales (access log).
- **Limitaciones declaradas**: la primaria es punto único de entrada, de Redis y de la URL pública; el estado de Terraform es local (el backend S3 no existe); el coste ya no es $0.
- **Discrepancia del CD**: el `deployed_sha` que imprime el log es un hash de 40 caracteres extraído de la salida SSM y no el commit (`13517663…` en lugar de `aef70bb`). El SHA real es el `git rev-parse HEAD` de cada nodo. Pendiente de corregir en `cd-deploy.yml`.
- Pendiente: reconciliar `specs/cross-cutting/infra-aws-free-tier/spec.md` y `specs/cross-cutting/ci-cd-devsecops/plan.md`, que aún describen una sola EC2 (SDD: las fichas se concilian al cerrar la fase).
