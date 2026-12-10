# Estado real del backend UTTT-GO

> Corte: 2026-12-08. El backend está **desplegado y operativo en Amazon AWS** según la evidencia de salud documentada, sobre `https://3.129.142.54.nip.io`. La postura técnica/operativa de seguridad se estima en **92/100** por los controles activos documentados; no es una certificación formal ni equivale a cumplimiento normativo externo. Bedrock y Media están implementados; la invocación de Bedrock con el perfil `us.amazon.nova-lite-v1:0` está verificada en vivo en producción: `POST https://3.129.142.54.nip.io/api/v1/products/generate-description` → HTTP 200 OK, `model` = `us.amazon.nova-lite-v1:0`, `generatedAt` = `2026-12-09T03:26:30.0011101Z` (evidencia aportada por el propietario; no reproducida por el agente). El intento con Haiku 4.5 devolvió `ResourceNotFoundException` por formulario de caso de uso de Anthropic pendiente.

## Cierre operativo de entrega (2026-11-26)

Estado de producción: **Activo**. La evidencia operativa vigente registra `GET /health` con `200 OK` y `MongoDB: Healthy` / `Redis: Healthy` en la instancia EC2. No se imprimen tokens, credenciales ni payloads en esta conciliación.

| Área integrada y desplegada | Evidencia de implementación |
|---|---|
| Auth y Perfil/Vendedor | API-001..010, login/sesión, perfiles propios y vendedor |
| Productos/Catálogo | API-011..015 y API-019, búsqueda, filtros, publicación y disponibilidad |
| Media S3/Rekognition | Presigned S3, moderación previa y estados fail-closed |
| Generación AI | `POST /api/v1/products/generate-description`, Bedrock, perfil `us.amazon.nova-lite-v1:0` cross-region (verificada en vivo en producción: `POST https://3.129.142.54.nip.io/api/v1/products/generate-description` → HTTP 200 OK, `model` = `us.amazon.nova-lite-v1:0`, `generatedAt` = `2026-12-09T03:26:30.0011101Z` (evidencia aportada por el propietario; no reproducida por el agente)), rate limit y fallback manual |
| Pedidos | API-023..029, compra directa, stock, estados y entrega |
| Reseñas | API-030/031, creación con moderación de comentario (Bedrock Guardrails), listado público solo con reseñas visibles y "Mis reseñas" (`GET /api/v1/sellers/me/reviews`, ficha aprobada 2026-12-09). Pedidos del comprador incluyen `hasReview` |
| Suspensión | API-040, suspensión/reactivación administrativa |
| Eliminación resiliente | API-005, anonimización CAS, pausa, revocación y outbox Media/S3 |
| Chat de pedidos | API-037/038, historial paginado, envío idempotente y purga TTL; SignalR/FCM pendientes fuera de alcance |

El smoke productivo sanitizado está en `scripts/smoke-prod.ps1`. Requiere `SMOKE_BASE_URL`, `SMOKE_EMAIL` y `SMOKE_PASSWORD` por variables de entorno; solo imprime nombre de sonda, código HTTP y milisegundos. No crea pedidos ni modifica device tokens.

La documentación de integración móvil está en `docs/guia-integracion-movil.md` §4.8. El trabajo documental y técnico utilizó agentes de IA, incluido OpenCode, además de herramientas MCP/integraciones de apoyo, Terraform y AWS CLI para declarar y comprobar la política IAM `catalog-bedrock-description`, el perfil de Bedrock y la operación en AWS; no se registran credenciales ni prompts/respuestas de IA. La aplicación en producción no ejecuta agentes autónomos internos.

La auditoría de `JWT_SECRET` no encontró referencias en `infra/ssm/` ni en `scripts/`. Se eliminaron los placeholders `SUPABASE_JWT_SECRET` de los entornos dummy DAST/fuzz de CI; las variables de runtime documentadas no contienen valores.

## 0. Conciliación de inventario y cumplimiento

> Corte de conciliación: 2026-11-25. Evidencia productiva aportada para este corte: CD #241 (PR #58), `GET /health` `200` con MongoDB y Redis saludables, y OpenAPI de producción con `device-tokens` y Reviews. Ninguna ruta se marca como 100% funcional sin prueba productiva de su flujo y sus pruebas pasando.

### API-003, API-005 y API-039

| Código | Verificado local | Verificado en producción | Spec aprobada | Evidencia y falta |
|---|---|---|---|---|
| API-003 `POST /api/v1/auth/logout` | **Sí**: implementación fusionada; `LogoutServiceTests`, `LogoutEndpointTests`, `LogoutSecurityTests` | **No acreditado en este checkout**. El propietario reporta PR #39 y fix de Supabase, pero falta SHA/run y una sonda de logout con cuenta de prueba | **Parcial**: reglas constitucionales y contrato de fase 02; falta cerrar la ficha/decisiones de refresh, repetición y coordinación móvil | `src/UTTTGO.Api/Modules/Identity/Controllers/LogoutController.cs`; tests de Logout; falta evidencia productiva reproducible sin imprimir tokens |
| API-005 `DELETE /api/v1/users/me` | **Sí**: implementación fusionada; unitarias, integración y seguridad específicas presentes | **Activo en el despliegue vigente**; la sonda operativa `/health` está verde. El flujo autenticado debe probarse con `scripts/smoke-prod.ps1` y credenciales de prueba suministradas fuera de Git | **Parcialmente aprobada**: DEC-003 aprobada el 2026-11-22; consistencia compartida sigue como seguimiento técnico | `src/UTTTGO.Api/Modules/Identity/Controllers/AccountDeletionController.cs`; `memoria.md` DEC-003; smoke autenticado pendiente de ejecución controlada |
| API-039 `GET /api/v1/admin/users` | **Sí**: implementación fusionada; unitarias, integración y seguridad específicas presentes | **Parcial**: existe sonda productiva `401` del 2026-11-08, pero no evidencia de `200` autenticado ni auditoría persistente | **Sí, con pendiente AC-005**: spec `specs/phase-02-auth-users/api-039-list-users/`; la auditoría de cambios depende de API-040 | `PROJECT_STATUS.md` §4.1 y `docs/qa-api-039.md`; falta curl productivo autenticado y cierre de `UnconfiguredAdminUsersAudit` |

### Cumplimiento contra el documento del proyecto

| Requisito | Estado | Verificado local | Verificado en producción | Spec/evidencia y falta |
|---|---|---|---|---|
| Notificaciones push FCM | **Parcial** | Implementación fusionada por PR #58: Firebase Admin SDK, registro/baja de tokens, outbox y dispatcher; pruebas locales específicas presentes | **Parcial**: OpenAPI de producción expone `device-tokens`, pero no hay evidencia de envío FCM productivo ni de `UNREGISTERED` | Falta prueba productiva controlada del registro, baja y envío; no marcar 100% por exposición OpenAPI |
| Logout | **Parcial** | API-003 y suites específicas presentes | **No acreditado** | Falta evidencia externa reproducible y cierre documental de refresh/coordinación móvil |
| Eliminar cuenta | **Parcial** | API-005 y suites específicas presentes | **No acreditado** | Falta evidencia externa de `204`, `409 ACTIVE_ORDER_CONFLICT` y revocación; DEC-003 requiere reconciliación técnica |
| Observabilidad / CloudWatch | **Parcial** | Compose, `awslogs`, health y configuración de CloudWatch documentados | **Parcial**: `GET /health` `200` el 2026-11-25 con MongoDB y Redis saludables | Falta evidencia productiva actual de logs y de correlación; `/health` por sí solo no cierra observabilidad |
| Caché Redis / catálogo | **Parcial** | Redis operativo para blacklist/rate limit; no hay caché de catálogo demostrada | **No acreditado para caché de catálogo** | Falta decisión y evidencia de `cache:{recurso}:{clave}`, TTL e invalidación; nunca cachear datos sensibles |
| Rate limiting | **Parcial** | Políticas Redis fail-closed y pruebas locales | **No acreditado por ruta** | Falta evidencia externa de `429` y de Redis caído en entorno no productivo controlado |
| Paginación | **Cumplido en contratos implementados** | Listados con `page`, `pageSize`, `totalCount` y pruebas | **No acreditado integralmente** | Falta evidencia productiva autenticada; no bloquea FCM |
| Compresión de respuestas | **Cumplido localmente** | ASP.NET Core usa Brotli/Gzip `Fastest`; prueba de integración verifica `Content-Encoding: gzip` y JSON descomprimido >1 KB; Nginx no comprime | **No acreditado** | Falta verificar el header en un despliegue productivo; la responsabilidad queda en ASP.NET Core |
| CORS y headers de seguridad | **Cumplido localmente** | `ClientsPolicy` deny-by-default, headers OWASP, CSP `/openapi`, no-store para Bearer y pruebas de seguridad | **No acreditado** | Falta verificar headers y CORS en un despliegue productivo |
| Versionamiento | **Parcial** | Prefijo `/api/v1` y política SemVer/DEP documentada | **No acreditado por release** | Falta aprobación formal del gate TASK-AUTH-007/008 y registro DEP de despliegues reales |
| Script de BD | **Parcial** | Índices Mongo y seeding idempotente; no hay migraciones SQL | **No** | Falta un procedimiento/script verificable de inicialización, índices, seed y limpieza local; Mongo no requiere migraciones EF |
| IaC crear/destruir | **Parcial** | Terraform existe, `fmt/init/validate` documentados y recursos declarados | **Creación aplicada; destrucción no acreditada** | Falta evidencia de plan de destrucción seguro y procedimiento aprobado; nunca ejecutar `apply/destroy` desde esta rama |

### Prioridad vigente

1. FCM sobre la spec aprobada de `feature/fcm-push`.
2. Cerrar faltantes baratos de la tabla, empezando por evidencia/configuración no destructiva y compresión/versionamiento solo tras aprobación.
3. Reviews y el Chat REST (API-037/038) ya están implementados y desplegados; Favorites tiene implementación local documentada. Su evidencia productiva de flujo sigue pendiente. SignalR y FCM de chat permanecen fuera del alcance aprobado y no se trabajarán sin una ficha nueva.

## 1. Stack, estructura y despliegue

> **Multi-EC2 (DEC-025, aprobada en constitución v2.10 y aplicada/verificada en producción el 2026-12-10):** dos EC2 `t3.micro` en `us-east-2`. Primaria `i-0394b36c6c435e08d` (`Role=primary`, `us-east-2b`, IP privada `172.31.24.239`, EIP `3.129.142.54`): Nginx con TLS, Redis con `requirepass` publicado solo en su IP privada, y 2 réplicas de la API. Secundaria `i-0c4781c714ac72be4` (`Role=secondary`, `us-east-2a`, IP privada `172.31.1.219`, IP pública `3.16.207.151`): 1 réplica de la API, sin Nginx ni TLS, con Redis por IP privada. Balanceo: Nginx de la primaria reparte entre sus réplicas y `172.31.1.219:8080` (verificado con el access log). El SG permite 6379 y 8080 solo entre nodos. MongoDB Atlas es compartido. CD-1 `cd-deploy.yml` (run `48668253179`, success) desplegó el commit `aef70bb` en ambos nodos. **Limitaciones:** la primaria es punto único de entrada y de Redis; si cae, la URL pública y la blacklist/rate limit de `/auth` caen con ella. El estado de Terraform es local; el backend S3 no existe todavía.

| Elemento | Estado real |
|---|---|
| Runtime | .NET 10 con SDK **10.0.400 (estable, no preview)**, C# 14, ASP.NET Core 10, monolito modular en un único proyecto API. |
| Paquetes de la API | `FluentValidation 12.0.0`, `MongoDB.Driver 3.11.0`, `StackExchange.Redis 2.7.27`, `System.IdentityModel.Tokens.Jwt 8.3.1`, `Microsoft.AspNetCore.OpenApi 10.0.9`, `Microsoft.OpenApi 2.7.5`, `FirebaseAdmin 3.4.0`, `AWSSDK.S3` y `AWSSDK.Rekognition`. SignalR y el backplane de chat siguen pendientes. |
| Pruebas | `xUnit 2.9.3`, `FluentAssertions 6.12.2`, `Microsoft.AspNetCore.Mvc.Testing 10.0.9`, `Testcontainers 4.16.0` (`Testcontainers.MongoDb`/`Testcontainers.Redis`). La suite E2E (`tests/UtttGo.IntegrationTests/EndToEnd`) levanta **MongoDB 7 y Redis 7 reales** en contenedores y dobla solo las fronteras externas de autenticación (Supabase/JWT/blacklist). |
| Nube | AWS `us-east-2`: 2 × EC2 t3.micro (Ubuntu 24.04): primaria con EIP `3.129.142.54` y secundaria `3.16.207.151` (DEC-025). Security Group con **80/443** desde Internet, **6379 y 8080 solo entre nodos**, 22 cerrado; S3 privado con CORS estricto (sin reglas por defecto), IAM Instance Profile, CloudWatch Logs, Systems Manager, Budget con alerta institucional. Terraform **aplicado por el propietario** (DEC‑018/020/021). |
| Contenedores | `docker-compose.yml`: `api` con `deploy.replicas: 2`, `redis:7-alpine` sin puertos publicados en red interna (`noeviction` + AOF), `nginx:alpine` con 80/443, `mongo:7` solo en perfil `local`. `docker-compose.prod.yml` (solo EC2) añade el driver `awslogs` para publicar los logs en `/utttgo/api/dev`, Redis con `requirepass` publicado en `REDIS_BIND_IP` y `REDIS_URL` autenticada. `docker-compose.node2.yml` (secundaria) ejecuta 1 réplica de la API publicada en `NODE_BIND_IP:8080`. |
| Estado en la instancia | **Operativo según evidencia del 2026-11-25**: CD #241 asociado a PR #58 y `GET /health` `200` con MongoDB y Redis saludables. El texto histórico de caída desde el 2026-11-18 queda superado por esta evidencia y no debe usarse como estado actual. |
| CI/CD | `ci-1.yml` y `cd-deploy.yml` mantienen los gates de restore, formato, build, tres suites, Gitleaks, publicación de imagen y despliegue por SSM. **CD #241 (PR #58) está registrado como despliegue vigente**; la evidencia productiva de este corte confirma `/health` `200`, pero no cierra por sí sola las pruebas funcionales autenticadas de cada ruta. |
| Logs | La salida de `api`, `nginx` y `redis` llega a CloudWatch Logs (`/utttgo/api/dev`, streams `api`/`nginx`/`redis`) por el driver `awslogs` de Docker con el Instance Profile (DEC‑021). En la EC2 `docker compose logs` **no** está disponible: `aws logs tail /utttgo/api/dev`. |
| Configuración | `.env.example` documenta `REDIS_URL`, `MONGODB_URI`, `MONGODB_DATABASE`, `SUPABASE_URL`, `SUPABASE_ANON_KEY`, `SUPABASE_JWKS_URL`, `SUPABASE_JWT_SECRET`, `SUPABASE_JWT_ISSUER`, `SUPABASE_JWT_AUDIENCE`, `S3_BUCKET_IMAGES`, `AWS_REGION` y los opcionales `TLS_DOMAIN`/`TLS_EMAIL` (si faltan, el TLS usa `3.129.142.54.nip.io`). Los valores reales viven **solo** en el entorno de la instancia y en secretos locales; nunca en Git. `appsettings.json` contiene únicamente quotas de rate limiting y registro. |

Estructura del árbol (sin `.git`, `.vs`, `bin`, `obj` ni `node_modules`):

```text
utttgo-backend/
├── .github/workflows/        # ci-1.yml, cd-deploy.yml
├── certbot/www/
├── ci-evidence/
├── docs/                     # constitution, traceability, academic-requirements, qa-*
├── infra/terraform/          # IaC AWS (aplicada)
├── material/                 # fuentes PDF/DOCX/XLSX (no son specs)
├── nginx/conf.d/
├── scripts/{ci,dev,tls}/     # auditoría NuGet, resumen de tests, siembra local de vendedor, aprovisionamiento TLS
├── skills/
├── specs/
│   ├── cross-cutting/        # api-health-probe, ci-cd-devsecops, infra-aws-free-tier
│   ├── phase-00-constitution/
│   ├── phase-02-auth-users/
│   ├── phase-03-catalog-offers/
│   └── phase-07-chat-realtime/
├── src/UTTTGO.Api/
│   ├── Modules/{Identity,Sellers,Admin}/
│   └── Shared/{Contracts,Health,Infrastructure,OpenApi}/
├── tests/{UtttGo.UnitTests,UtttGo.IntegrationTests,UtttGo.SecurityTests}/
├── AGENTS.md, Dockerfile, docker-compose.yml, memoria.md, nginx/, setup.sh
└── UTTTGO.Backend.slnx
```

## 2. Endpoints realmente presentes

Las rutas se derivan de los atributos de los controladores y de `Program.cs`. La ruta de plantilla `/WeatherForecast` **ya fue eliminada**: no existe el directorio `Controllers/` de plantilla. Los errores usan el contrato único `{ correlationId, status, code, message }`.

| Método | Ruta | Acceso | Salida | Servicios reales (AWS) |
|---|---|---|---|---|
| POST | `/api/v1/auth/register` | Público | `202` genérico; `400`/`413`/`422`/`429`/`503` | Supabase signup + perfil local en Atlas + rate limit en Redis. |
| POST | `/api/v1/auth/login` | Público | `200` (`accessToken`, `expiresIn`, `tokenType`, `user`); `400`/`401`/`429`/`503` | Supabase password grant + confirmación + perfil en Atlas + blacklist/rate limit en Redis. |
| POST | `/api/v1/auth/forgot-password` | Público | `200` genérico (igual exista o no la cuenta); `400`/`413`/`429`/`503` | Ficha `password-recovery` (aprobada por el propietario 2026-12-10). Supabase `recover` + rate limit por IP y correo en Redis. Sin deep link en backend. |
| POST | `/api/v1/auth/reset-password` | Público | `200` (`message`, sin sesión); `400` `WEAK_PASSWORD`/`VALIDATION_ERROR`, `401` `INVALID_RESET_TOKEN`, `413`/`429`/`503` | Ficha `password-recovery`. Supabase `PUT /auth/v1/user` con el access token; logout global best-effort tras éxito. |
| GET | `/api/v1/auth/me` | Bearer | `200` (`id`, `email`, `displayName`, `roles`, `accountStatus`); `401`/`404`/`503` | JWT validado (firma/issuer/audience/expiración) + `revoked:{jti}` en Redis + perfil en Atlas. |
| GET | `/api/v1/users/me` | Bearer | `200` (`id`, `displayName`, `email`, `phone`, `avatarUrl`, `roles`); `401`/`503` | Sesión + Atlas + Media para activos aprobados propios. |
| PATCH | `/api/v1/users/me` | Bearer | `200` perfil propio; `400`/`401`/`409`/`503` | Sesión + CAS por `version` en Atlas. Solo `displayName`/`phone`. |
| GET | `/api/v1/sellers/{sellerId}` | Público | `200` (`sellerId`, `displayName`, `ratingAverage`, `ratingCount`, `isActive`); `400`/`404`/`429`/`503` | Atlas (`sellers`) + Reviews + rate limit en Redis. |
| GET | `/api/v1/admin/users` | Bearer + rol `Admin` | `200` (`items`, `page`, `pageSize`, `totalCount`); `400`/`401`/`403`/`429`/`503` | Sesión + listado paginado en Atlas. Roles del perfil local, nunca del JWT. |
| GET | `/health` | Público | `200` `{"status":"Healthy","checks":{...}}`; `429`/`503` | Pings acotados a Atlas y Redis; falla cerrada sin revelar la dependencia. Sonda operativa, no ficha funcional. |
| POST | `/api/v1/sellers/activation-requests` | Bearer + cuenta `Active` | `201`/`200` (perfil de negocio con `sellerId`, `storeName`, `description`, `phone`, `status: "Active"`); `400`/`401`/`403`/`404`/`409`/`429`/`503` | **Sprint 1 de la fase 03**: autoactivación sin aprobación administrativa (DEC‑002); asigna el rol `Seller` en el perfil local. **Alineado con el móvil (2026-11-16)**: el cuerpo acepta solo `storeName`, `description` y `phone`. |
| GET | `/api/v1/sellers/me` | Bearer | `200` perfil de negocio propio (`storeName`, `description`, `phone`, `status`, `isActive`, `roles`); `401`/`404` `SELLER_PROFILE_NOT_FOUND`/`429`/`503` | Ficha nueva aprobada (DEC‑019.d). No expone `email`, `supabaseUserId` ni `version` (el `phone` es el contacto del negocio). |
| PATCH | `/api/v1/sellers/me` | Bearer | `200`; `400`/`401`/`404`/`409`/`429`/`503` | Edición del propio perfil con control de concurrencia por `version`; acepta solo `storeName`, `description` y `phone`. |
| GET | `/openapi/v1.json` | Público | `200` documento OpenAPI (todos los entornos, antes solo Development) | Sin servicios externos. No es ficha funcional. |
| GET | `/openapi` | Público | `200` HTML con Swagger UI de solo lectura (`tryItOut` deshabilitado) | CDN de Swagger UI; documentación para el equipo móvil (`docs/mobile-integration.md`). |
| GET | `/api/v1/categories` | Público | `200` (`items`, `page`, `pageSize`, `totalCount`); `400`/`429`/`503` | Atlas (`categories`, dueño Catalog) + rate limit en Redis. **Sembradas en la instancia el 2026-11-16** (`CATALOG_SEED_ENABLED=true`, upsert idempotente por `normalizedName`): `Comida Preparada`, `Bebidas`, `Snacks`. |
| GET | `/api/v1/products` | Público | `200` (`items`, `page`, `pageSize`, `totalCount`); `400`/`429`/`503` | Atlas (`products`, dueño Catalog) + filtros `search`/`categoryId`/`minPrice`/`maxPrice`/`rating` + rate limit en Redis. |
| GET | `/api/v1/products/{productId}` | Público | `200`; `400`/`404`/`429`/`503` | Atlas (`products`); solo productos del vendedor en estado `Active` con categoría activa. |
| GET | `/api/v1/sellers/me/products` | Bearer + rol `Seller` + cuenta `Active` | `200` (`items`, `page`, `pageSize`, `totalCount`); `400` `VALIDATION_ERROR`/`401`/`403` `SELLER_ACCOUNT_NOT_ACTIVE`/`SELLER_ROLE_REQUIRED`/`429` `RATE_LIMITED`/`503` `CATALOG_UNAVAILABLE` | **Ruta adicional con ficha aprobada (2026-12-09)**: [`seller-own-products`](specs/bloque-2-funcionalidades/seller-own-products/spec.md). Atlas (`products`, dueño Catalog) filtrado por el `sellerId` del perfil; excluye `Deleted` e incluye `Paused`; orden `createdAt` descendente. Usa el gate de escritura `catalog-write` (decisión abierta en la ficha). |
| POST | `/api/v1/products` | Bearer + rol `Seller` | `201`; `400`/`401`/`403`/`404`/`409`/`422` `IMAGE_NOT_AVAILABLE`/`429`/`503` | Atlas (`products` + `categories`) + Media S3/Rekognition + rate limit en Redis. El precio, stock y estado los fija el servidor según el vendedor propietario. |
| PATCH | `/api/v1/products/{productId}` | Bearer + dueño | `200`; `400`/`401`/`403`/`404`/`409`/`429`/`503` | Atlas (`products`) con CAS por `version`; solo su propio producto. |
| PATCH | `/api/v1/products/{productId}/availability` | Bearer + dueño | `200`; `400`/`401`/`403`/`404`/`409`/`429`/`503` | Atlas (`products`) con CAS por `version`; pausa/reanudación del producto. El cuerpo usa `status` (`Active`/`Paused`). |
| POST | `/api/v1/orders` | Bearer + cuenta `Active` | `201`; `200` (replay con la misma `Idempotency-Key` y cuerpo); `400` `VALIDATION_ERROR`/`INSUFFICIENT_STOCK`; `401`/`403` `ACCOUNT_NOT_ACTIVE`/`404` `PRODUCT_NOT_FOUND`/`409` `IDEMPOTENCY_KEY_REUSED`/`422` `PRODUCT_NOT_AVAILABLE`/`429`/`503` `ORDER_UNAVAILABLE` | **Fase 1 (API-023)**: Atlas (`orders`, dueño Orders) + reserva atómica de stock en `products` vía el contrato publicado por Catalog + `pickupPoint` de `sellers` + rate limit en Redis. Total server-side (`unitPrice` × `quantity`). Acepta `notes` opcional (≤250 caracteres). Las claves de idempotencia no expiran. |
| GET | `/api/v1/orders/mine` | Bearer | `200` (`items`, `page`, `pageSize`, `totalCount`); `400`/`401`/`429`/`503` | **Fase 1 (API-024)**: Atlas (`orders`) filtrado por el comprador autenticado; filtro opcional `status`. Cada ítem publica `sellerId`, `buyerId`, `productName`, `unitPrice`, `quantity` y `totalAmount`. |
| GET | `/api/v1/orders/{orderId}` | Bearer + participante | `200`; `401`/`404` `ORDER_NOT_FOUND`/`429`/`503` | **Fase 1 (API-025)**: Atlas (`orders`); solo el comprador o el vendedor del pedido (un tercero recibe `404`). Publica `buyerId`, `sellerId`, `productName`, `unitPrice`, `quantity`, `totalAmount`, `status`, `notes` y `createdAt`. |
| POST | `/api/v1/orders/{orderId}/cancel` | Bearer + comprador | `200`; `401`/`403` `ORDER_FORBIDDEN`/`404` `ORDER_NOT_FOUND`/`409` `ORDER_STATE_CONFLICT`/`429`/`503` `ORDER_UNAVAILABLE` | **Fase 2 (API-026)**: Atlas (`orders` + `orderAuditLogs`) con CAS; solo el comprador y solo desde `Pending`; libera la reserva de stock de forma idempotente, fija `completedAt` y es idempotente al repetirse. |
| PATCH | `/api/v1/orders/{orderId}/status` | Bearer + vendedor | `200`; `400` `VALIDATION_ERROR`/`401`/`403` `ORDER_FORBIDDEN`/`404` `ORDER_NOT_FOUND`/`409` `ORDER_STATE_CONFLICT`/`ORDER_VERSION_CONFLICT`/`429`/`503` | **Fase 2 (API-027)**: Atlas (`orders`) con CAS por `version`; solo el vendedor del pedido; `Pending→Accepted`, `Pending→Rejected`, `Accepted→InPreparation`, `InPreparation→Ready`. `Delivered` y `CancelledByBuyer` se rechazan. |
| POST | `/api/v1/orders/{orderId}/delivery-token` | Bearer + comprador | `201`; `401`/`403` `ORDER_FORBIDDEN`/`404` `ORDER_NOT_FOUND`/`409` `ORDER_STATE_CONFLICT`/`429`/`503` | **Fase 2 (API-028)**: solo el comprador y solo con el pedido en `Ready`; devuelve `{orderId, token, expiresAt}`; en Atlas solo se guarda el hash SHA-256 del token con su expiración (TTL 900 s). El QR lo genera el móvil. |
| POST | `/api/v1/orders/{orderId}/delivery-confirmations` | Bearer + vendedor | `200`; `401`/`403` `ORDER_FORBIDDEN`/`404` `ORDER_NOT_FOUND`/`409` `ORDER_STATE_CONFLICT`/`ORDER_VERSION_CONFLICT`/`DELIVERY_TOKEN_ALREADY_USED`/`422` `DELIVERY_TOKEN_INVALID`/`DELIVERY_TOKEN_EXPIRED`/`429`/`503` | **Fase 2 (API-029)**: `Ready→Delivered` con CAS (estado, versión y hash del token); fija `deliveredAt`/`completedAt`, marca el token como usado y confirma la reserva de stock. El token es de un solo uso. |
| GET | `/api/v1/sellers/me/orders` | Bearer + rol `Seller` + cuenta `Active` | `200` (`items`, `page`, `pageSize`, `totalCount`); `400`/`401`/`403` `SELLER_ROLE_REQUIRED`/`SELLER_ACCOUNT_NOT_ACTIVE`/`429`/`503` | **Fase 4, ficha nueva aprobada (D-ORD-05, 2026-11-18)**: Atlas (`orders`, dueño Orders) filtrado por el `sellerId` del perfil autenticado; cada ítem publica `role: "seller"` y los campos de `OrderSummaryResponse`; filtro opcional `status`; rate limit `order-read` fail-closed. `/orders/mine` no cambia. |

Refresh y recuperación de contraseña no son endpoints backend: Supabase Auth es su dueño por DEC-024. Media, FCM, Reviews, logout (API‑003), eliminación de cuenta (API‑005), suspensión (API‑040) y Chat (API‑037/038) tienen implementación local documentada; el Chat REST y su purga TTL están desplegados. La evidencia productiva individual queda separada en §0 y en el cierre operativo. La eliminación puntual de producto sigue sin ruta aprobada. SignalR y FCM de chat permanecen pendientes y fuera de alcance; la evidencia externa de cada flujo sigue pendiente.

## 3. Servicios externos y configuración

| Servicio | Cliente en código | Variables leídas | Estado |
|---|---|---|---|
| MongoDB Atlas | `MongoClient`/`MongoStore` (`Shared/Infrastructure/MongoOptions.cs`), colecciones `users` y `sellers` | `MONGODB_URI`, `MONGODB_DATABASE` | **Real y operativo**; índices de `users` y `sellers` al arrancar; un fallo de índice no impide el arranque. |
| Redis | `IConnectionMultiplexer` + `RedisRateLimiter` + `RedisJwtGate` | `REDIS_URL` | **Real y operativo**: rate limiting distribuido, blacklist JWT (`revoked:{jti}`) y healthcheck. |
| Supabase Auth | `SupabaseAuthClient` (HTTP a `/auth/v1/signup`, `/token`, `/user`) | `SUPABASE_URL`, `SUPABASE_ANON_KEY`, `SUPABASE_JWKS_URL`, `SUPABASE_JWT_SECRET`, `SUPABASE_JWT_ISSUER`, `SUPABASE_JWT_AUDIENCE` | **Real y operativo**; el JWT se valida por JWKS o HMAC. |
| Amazon S3 | `S3MediaObjectStore` | `S3_BUCKET_IMAGES`, `AWS_REGION` | Bucket privado; presigned PUT/GET y purga de assets desde backend. |
| Amazon Rekognition | `RekognitionImageModerator` | `MODERATION_MIN_CONFIDENCE` | Moderación previa fail-closed integrada en Media. |
| Amazon Bedrock Guardrails (moderación de texto) | `BedrockGuardrailClient` + `TextModerationService` (`Shared/Moderation`) | `BEDROCK_GUARDRAIL_ID`, `BEDROCK_GUARDRAIL_VERSION`, `BEDROCK_GUARDRAIL_TIMEOUT_SECONDS` | **Implementado en la rama `feat/bedrock-text-moderation`; no desplegado.** Guardrail aún no creado en AWS (requiere `terraform apply` del propietario). Fail-closed: sin `BEDROCK_GUARDRAIL_ID` responde `503`. Ficha aprobada por el propietario (2026-12-09): `specs/bloque-2-funcionalidades/text-moderation/spec.md`. |
| Firebase Cloud Messaging | `FirebaseAdminNotificationSender` (`FirebaseAdmin 3.4.0`) | `FIREBASE_CREDENTIALS_JSON` o `FIREBASE_CREDENTIALS_PATH` | Implementado en main; el sender queda desactivado si falta la credencial. Falta prueba productiva de envío y limpieza `UNREGISTERED`. |
| SignalR | **No implementado** | — | Fuera del alcance aprobado de API-037/038; con 2 réplicas requiere backplane Redis. El chat REST funciona por consulta HTTP. |

## 4. Verificación: sondas externas y suites locales

### 4.1 Sondas contra la instancia (2026-11-08 y 2026-11-11, desde Internet)

| Sonda | Resultado |
|---|---|
| `GET /health` | `200` `{"status":"Healthy","checks":{"mongodb":"Healthy","redis":"Healthy"}}` |
| `GET /api/v1/auth/me` | `401` `UNAUTHORIZED` (contrato de error único con `correlationId`) |
| `GET /api/v1/users/me` | `401` `UNAUTHORIZED` |
| `GET /api/v1/sellers/000000000000000000000000` | `404` `SELLER_NOT_FOUND` → **Atlas responde** (antes `503`) |
| `GET /api/v1/admin/users?page=1&pageSize=20` | `401` `UNAUTHORIZED` |
| CD‑1 (push a `main`, 2026-11-08) | Run **verde**: clonado en la EC2, despliegue del SHA, 2 réplicas sanas, smoke y evidencia con la sonda `/health` |
| Despliegue por SSM (2026-11-11, SHA `355db03`) | **Verde**: `aws ssm send-command` → documento `utttgo-dev-deploy` → fetch del SHA exacto → `docker compose` con el override de producción → **2/2 réplicas sanas**, `GET /api/v1/auth/me` → `401`, `GET /health` → `200` |
| Security Group (2026-11-11) | Ingress real: **solo 80 y 443** (`0.0.0.0/0`); el 22 está cerrado y el acceso se hace por SSM |
| CloudWatch Logs (2026-11-11) | Streams `api`, `nginx` y `redis` recibiendo eventos del stack en producción (`aws logs tail /utttgo/api/dev`) |
| Budget (2026-11-11) | `utttgo-dev-zero-cost-guard`: COST, USD, MONTHLY, límite 1 USD, **notificación `ACTUAL`/`GREATER_THAN`/umbral 0 % en estado `OK`**; `ActualSpend` 0.00 USD y Cost Explorer del mes en 0.00 USD |

Estas sondas prueban **disponibilidad, enrutamiento y operación de la infraestructura**, no el flujo autenticado completo: la validación con una cuenta real `@uttt.edu.mx` confirmada en Supabase queda como evidencia del Sprint 1 (TASK‑SELLER‑041).

### 4.2 Suites locales

`dotnet build -c Release` sin errores (0 advertencias) · `dotnet format --verify-no-changes` sin diferencias · **289 unitarias + 231 de integración + 128 de seguridad en verde** (648 pruebas; el Sprint 2 del catálogo y la Fase 1 de pedidos añadieron 183). **Las suites de endpoint usan dobles**; la suite E2E (`tests/UtttGo.IntegrationTests/EndToEnd`) sí usa **MongoDB 7 y Redis 7 reales en Testcontainers** y dobla solo la autenticación externa. El histórico por endpoint está en `docs/qa-api-*.md`.

**Fase 2 de pedidos (2026-11-16, rama `feature/orders-phase2-status-qr`)**: `dotnet build -c Release` sin errores ni advertencias · `dotnet format --verify-no-changes` sin diferencias · **331 unitarias + 260 de integración + 138 de seguridad en verde** (729 pruebas; la Fase 2 añadió 81).

**Alineación del contrato con el equipo móvil (2026-11-16)**: `dotnet build -c Release` sin errores ni advertencias · `dotnet format --verify-no-changes` sin diferencias · **331 unitarias + 268 de integración + 140 de seguridad en verde** (739 pruebas).

**Cierre de huecos de pruebas de seguridad (2026-12-06)**: `dotnet build UTTTGO.Backend.slnx -c Release --no-restore` sin errores · `dotnet format --verify-no-changes` sin diferencias · **439 unitarias + 351 de integración + 230 de seguridad en verde** (1020 pruebas). Se añadieron `AdminCategorySecurityTests`, `SellerOrdersSecurityTests` y `RefreshSecurityTests`; con ellas los 50 endpoints funcionales cuentan con prueba de seguridad directa (antes faltaban categorías Admin, `GET /sellers/me/orders` y refresh). El conteo de seguridad previo era 199.

Además, contra **MongoDB 7 real** (contenedor local) se validó el diseño del Sprint 1: el índice único **parcial** `ownerUserId_unique` convive con documentos heredados sin `ownerUserId`, rechaza el duplicado con error `11000` y la activación por `version` se aplica de forma condicional. Smoke con el stack local completo (2 réplicas + Nginx + Redis + Mongo): `/health` → `200` con `mongodb` y `redis` en `Healthy`; las tres rutas de vendedor responden `401` sin token válido.

Evidencia de la Fase 1 de pedidos (2026-11-16, rama `feature/orders-phase1-p1`): compra completa con Mongo real (alta de vendedor, producto, compra, reserva de stock, `/orders/mine`, detalle del comprador y del vendedor, `404` para un tercero y auditoría `Created`), **carrera de `Idempotency-Key`** (dos compras simultáneas con la misma clave → un `201`, un `200`, un solo pedido y el stock reservado una vez) y **carrera de stock** (dos compradores simultáneos sobre una unidad → un `201` y un `400 INSUFFICIENT_STOCK`, stock final `0`, sin sobreventa).

Evidencia de la Fase 2 de pedidos (2026-11-16, rama `feature/orders-phase2-status-qr`): ciclo completo con Mongo y Redis reales `Pending → Accepted → InPreparation → Ready → delivery-token → delivery-confirmations` (`Delivered` con `deliveredAt`, `completedAt`, `version = 5`, hash SHA-256 del token en el documento y stock comprometido), cancelación con devolución del stock y **carrera de `version`** (dos `PATCH /status` simultáneos con la misma versión → un `200` y un `409 ORDER_VERSION_CONFLICT`).

### 4.3 Verificación multi-EC2 (DEC-025, 2026-12-10)

| Comprobación | Evidencia (2026-12-10, UTC) |
|---|---|
| Instancias `running` en zonas distintas | `describe-instances` en `us-east-2`: primaria `i-0394b36c6c435e08d` en `us-east-2b`; secundaria `i-0c4781c714ac72be4` en `us-east-2a`; ambas `t3.micro`. |
| PR fusionado | PR #109, merge `aef70bb` (22:55 UTC). |
| CD en verde | `cd-deploy.yml` run `48668253179`, `success`, sobre `main`. Desplegó `aef70bb` en la primaria (2/2 réplicas sanas, TLS ok) y en la secundaria (1/1 réplica sana). |
| Salud pública | `https://3.129.142.54.nip.io/health` → `200` `{"status":"Healthy","checks":{"mongodb":"Healthy","redis":"Healthy"}}`. |
| Salud interna secundaria | `http://172.31.1.219:8080/health` → `200` `Healthy` (MongoDB y Redis), consultado por SSM. |
| Redis con contraseña | `redis-cli` sin credenciales devuelve `NOAUTH Authentication required.` |
| Balanceo | 12 peticiones públicas a `/health`: el access log de Nginx de la primaria reparte entre `172.31.1.219:8080` (secundaria) y las réplicas locales (`api`). Las últimas 12 peticiones del log: 5 hacia `172.31.1.219:8080` (secundaria) y 7 hacia las réplicas locales de la primaria (`172.18.0.3` y `172.18.0.5`). Todas `200`. |

Discrepancia conocida: la línea `SHA desplegado en la instancia` del log de CD muestra
`13517663…` para ambos nodos. El `deployed_sha` se extrae del último hash de 40 caracteres de la
salida SSM, y ese hash no es el commit. El SHA real de cada nodo (`git rev-parse HEAD`) es
`aef70bb` (ver las líneas `SHA desplegado (git rev-parse HEAD)` del mismo log). Corregir la extracción en `cd-deploy.yml` es trabajo pendiente.

La configuración activa de Nginx se comprobó con `nginx -T` en el contenedor de la primaria, que vuelca y valida la configuración.
La conexión de la secundaria a MongoDB Atlas la confirma su `/health`.

## 5. Documentación SDD presente

| Archivo(s) | Contenido y estado |
|---|---|
| `docs/constitution.md` | **v2.6**: nube AWS (DEC‑018), DEC‑019 (retirada de API‑016, identidad del vendedor, ficha `GET /api/v1/sellers/me`, alcance del Sprint 1) y DEC‑020/021 (cierre de exposición de la EC2, CD por SSM, Budget con alerta, CORS estricto y logs en CloudWatch Logs). |
| `AGENTS.md` | Manual operativo SDD **v2.6**, alineado con la constitución y con la sonda `/health`. |
| `memoria.md` | Registro vivo de decisiones, dependencias, mapa de colecciones y estado de fases. |
| `docs/traceability.md` | Matriz de las 42 fichas + fichas nuevas, con el estado real de cada ruta y la evidencia de despliegue. Incluye el bloque «Contrato publicado para el equipo móvil» (guía, OpenAPI con `servers` HTTPS y esquemas explícitos, seeding de categorías en la EC2). |
| `docs/academic-requirements-phase-02.md`, `docs/decisiones-pendientes-fase-02.md` | Matriz académica y decisiones técnicas pendientes de la fase 02 (OTP, refresh, SemVer). |
| `docs/qa-api-*.md` | Evidencia de QA local con dobles de API‑001/002/004/006/007/008/039. |
| `docs/mobile-integration.md` | Guía para el equipo móvil: base HTTPS (`3.129.142.54.nip.io`), OpenAPI/Swagger, JSON real de login y flujo de 3 pasos de verificación de correo antes del login. |
| `docs/guia-integracion-movil.md` | **Contrato único para el equipo móvil (API-005 actualizado 2026-11-22)**: JSON reales de autenticación, vendedores, catálogo (API-011..015/019), pedidos (API-023..029), listado del vendedor D-ORD-05, chat REST (API-037/038), eliminación de cuenta `DELETE /api/v1/users/me`, contrato de error, rate limits por ruta, flujo mínimo de integración y límites conocidos (sin imágenes, sin DELETE de producto). |
| `specs/phase-02-auth-users/*` | Identidad, usuarios y vendedores: contratos y tareas con gates documentales abiertos (TASK‑AUTH‑002/003/007/008). |
| `specs/phase-03-catalog-offers/*` | **v2.1 aprobada para el Sprint 1 (vendedor)** por DEC‑019; el Sprint 2 (catálogo y categorías) está implementado (API‑011..015/019) y sus fichas atómicas siguen PENDIENTE de conciliación. |
| `specs/phase-04-orders-cash/*` | **v0.5**: Fase 1 (API‑023/024/025) y Fase 2 (API‑026/027/028/029) aprobadas e implementadas el 2026-11-16; ficha nueva `GET /api/v1/sellers/me/orders` (D-ORD-05) implementada y probada el 2026-11-18; las decisiones D‑ORD‑15..19 registran el diferimiento de notificaciones/Reviews, el QR en el móvil, el alcance de `Rejected` y el tratamiento de los fallos de stock. |
| `specs/cross-cutting/api-health-probe/*` | v1.1: ficha de `GET /health` (HP‑01..HP‑11) con el fix del registro de la sonda en CD‑1. |
| `specs/cross-cutting/ci-cd-devsecops/*` | Requisitos, secuencia y tareas de CI‑1/CD‑1 con la evidencia del run verde y el nuevo camino de despliegue por SSM. |
| `specs/cross-cutting/infra-aws-free-tier/*` | INFRA‑01..15: IaC aplicada y cierre verificado (SG sin 22, Budget con alerta, CORS estricto, logs en CloudWatch Logs); pendientes el `description` del SG, el backend remoto de estado y el build de la imagen en CI. |
| `specs/phase-07-chat-realtime/spec.md` | Contrato del chat temporal (DEC‑005): API-037/038 REST y purga TTL implementados y desplegados; SignalR/FCM fuera de alcance. |

## 6. Faltantes o configuraciones a revisar

- **TLS y dominio:** el flujo usa el hostname `3.129.142.54.nip.io` o `TLS_DOMAIN` configurado, Let's Encrypt por `webroot`, redirección HTTP `301` y HSTS. CD-1 es fail-closed: si Certbot, `nginx -t` o `GET https://<dominio>/health` no responden `200`, detiene el stack y el job falla. La evidencia productiva debe actualizarse después del siguiente despliegue.
- **Media e imágenes (fase 05):** implementación y contrato completados localmente para `upload-url`, `complete` y `confirm`, con presigned PUT/GET, estados CAS y pruebas Mongo/Redis/LocalStack. La aceptación de IAM, privacidad S3 y proveedor Rekognition real sigue pendiente; la evidencia local no basta para afirmar producción 100%.
- **Bedrock:** implementación y contrato completados para `POST /api/v1/products/generate-description`, con perfil `us.amazon.nova-lite-v1:0`, política Terraform `catalog-bedrock-description`, rate limit Redis y fallback manual. La disponibilidad del perfil se comprobó con AWS CLI; la invocación productiva está verificada en vivo en producción: `POST https://3.129.142.54.nip.io/api/v1/products/generate-description` → HTTP 200 OK, `model` = `us.amazon.nova-lite-v1:0`, `generatedAt` = `2026-12-09T03:26:30.0011101Z` (evidencia aportada por el propietario; no reproducida por el agente).
- **Catálogo (Sprint 2 de la fase 03):** `products` y `categories` **ya existen** (API‑011..015/019: búsqueda, filtros, publicación y disponibilidad del vendedor); sus fichas atómicas siguen PENDIENTE de conciliación y no hay filtro público `sellerId` y la vista “mis productos” existe en `GET /api/v1/sellers/me/products` (ficha `seller-own-products`, aprobada 2026-12-09).
- **Pedidos (Fases 1 y 2 de la fase 04):** API‑023/024/025 y API‑026/027/028/029 implementadas con `orders` y `orderAuditLogs`; el PR #25 está fusionado (`cac164f`) pero **falta el despliegue por CD‑1** (el CI‑1 del merge commit falló por el flake del contenedor de MongoDB en la E2E y el CD‑1 quedó *skipped*; el arreglo está en el **PR #26 con CI‑1 en verde**, pendiente de fusión). La notificación push (fase 08) y el hecho de Reviews (fase 06) siguen diferidos por D‑ORD‑15. El listado de pedidos del vendedor existe en `GET /api/v1/sellers/me/orders` (D‑ORD‑05, implementado y probado con `GetSellerOrdersTests` y `SellerOrdersSecurityTests`).
- **Sesiones:** API‑003 logout está fusionada; refresh, recuperación y verificación de correo pertenecen a Supabase Auth por DEC-024. La evidencia productiva y la coordinación móvil siguen pendientes.
- **OTP y correo:** el backend no envía ni verifica OTP; el móvil usa operaciones Supabase (`verifyOtp`/`resend`). SMTP institucional y costo cero siguen pendientes (TASK‑AUTH‑002).
- **Middleware de autenticación y CORS:** no hay `AddAuthentication()`/`UseAuthentication()`; la validación del JWT se hace por servicio con gate de Redis. No hay política CORS (irrelevante para móvil nativo; necesaria si hay cliente web).
- **Auditoría administrativa:** `UnconfiguredAdminUsersAudit` no persiste eventos (AC‑005 abierto por API‑040).
- **Pruebas contra dependencias reales:** la suite E2E ya usa **Testcontainers** (MongoDB 7 y Redis 7) para catálogo y pedidos; falta el entorno no productivo contra Atlas, Supabase real, S3/Content Safety y FCM.
- **Autenticación de CI en AWS:** CD‑1 está preparado para OIDC mediante la variable `AWS_DEPLOY_ROLE_ARN` del environment `production`. El usuario IAM `utttgo-dev-github-actions-deploy` queda como fallback hasta validar OIDC en producción; después se revocan sus claves y se elimina por Terraform.
- **Tiempo de despliegue:** el build de la imagen ocurre en la t3.micro con los CPU credits agotados (balance ≈ 282/3000) y la publicación de .NET tardó **≈ 29 min**. Por eso el run de CD **44255395753** (2026-11-18) se canceló al cumplir `timeout-minutes` (75 min) con el build todavía en curso y dejó el stack sin responder (sonda `000`). **Resuelto por DEC-022**: la imagen se construye en GitHub Actions y se publica en GHCR; la instancia solo descarga y levanta. Pendiente: run de CD‑2 en verde con `GET /health` 200 y el `terraform apply` del propietario para re-sincronizar el documento SSM con el nuevo `deploy.sh`.
- **`description` del Security Group:** conserva el texto histórico porque es `ForceNew`; el estado real está en la etiqueta `Ingress`. Se corrige en el próximo reemplazo consciente de la instancia (junto con el rollover de AMI).
- **Terraform:** backend remoto del estado (S3 + DynamoDB) pendiente antes de producción; el estado sigue local y fuera de Git.
- **Secretos:** las credenciales de Atlas y Supabase fueron rotadas tras exponerse en una conversación; los valores viven solo en el entorno de la instancia. No documentarlos ni versionarlos.
- **API‑016:** resuelta por DEC‑019 (no se implementa ni redirige). La eliminación de producto sigue **sin ficha aprobada**.
- **`AllowedHosts: "*"`** es control de hosts, **no** una política CORS.

### Cinco bloqueos principales (ordenados por impacto)

1. **HTTPS con dominio:** el código TLS ya está listo (nip.io + Let's Encrypt, costo $0); falta el `terraform apply` del documento SSM y el despliegue que emite el certificado para que la app móvil cumpla las políticas de las tiendas.
2. **Media y evidencia externa:** el flujo local existe; faltan validación IAM, privacidad S3, proveedor real y evidencia productiva de imágenes.
3. **Ciclo de sesión:** logout existe; refresh y recuperación son responsabilidad de Supabase Auth, con coordinación móvil y evidencia productiva aún pendientes.
4. **Secretos de CI en AWS:** sin la clave del usuario IAM de despliegue, el pipeline no puede publicar en la EC2 (el camino manual por SSM sí está validado).
5. **Gates SDD y pruebas reales:** cierre documental de fase 02 (TASK‑AUTH‑007/008), aprobación del Sprint 2 y pruebas contra Atlas/Redis reales en un entorno no productivo.
