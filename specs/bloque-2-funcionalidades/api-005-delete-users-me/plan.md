# API-005 - Eliminar cuenta propia - plan

Estado de aprobación de la ficha: APROBADA por el propietario, 2026-11-22 (alcance funcional DEC-003; gates técnicos abiertos).

## Autoridad y alcance

Constitucion -> spec.md -> este plan -> task.md. Identity coordina la baja y solo modifica `users` y `accountDeletionOperations`; los modulos dueños exponen contratos para sus propios datos.

## Arquitectura existente

`AccountDeletionController` expone DELETE y consulta de recuperación; el servicio usa `IAuthenticatedLocalProfileReader`. `users` y `accountDeletionOperations` pertenecen a Identity; Catalog y Orders se consumen mediante `IAccountDeletionCatalog` e `IActiveOrderReader`. No se accede a colecciones ajenas desde Identity.

## Secuencia técnica

En el flujo implementado: validar JWT, `auth_time` reciente (o `iat` reciente si falta) **y** marca Redis de login explícito → adquirir fence Redis de usuario/vendedor → consultar pedidos activos → crear/obtener `accountDeletionOperations` por UUID y prueba hasheada → revocar Redis → anonimizar `users` con CAS → pausar productos del vendedor → persistir outbox de Media → intentar limpiar device tokens best-effort → marcar operación completada → intentar logout global Supabase best-effort **dentro del lease del fence** → liberar el fence → responder `204`. Orders adquiere el mismo fence y revalida estado antes de reservar stock. El worker recupera operaciones `Pending`, `RequiresIntervention` y `Processing` stale tras reinicios, aun con JWT expirado. `deletedUserRef` es un UUID aleatorio estable. La purga S3 posterior usa reintentos con lease; su resultado se consulta mediante `mediaPurgeStatus`. Esto describe código presente, no una garantía adicional de revocación global ni una aprobación técnica nueva.

## Componentes involucrados

| Capa | Componente | Responsabilidad |
|---|---|---|
| Controller | `Modules/Identity/Controllers/AccountDeletionController.cs` | DELETE `/api/v1/users/me` y GET `/api/v1/users/me/deletion/{operationId}`; headers de operación y prueba. |
| Application | `Modules/Identity/Application/DeleteOwnAccountService.cs` | Orquestacion e idempotencia. |
| Infrastructure | `MongoUserRepositories.cs`, `SupabaseSessionRevoker.cs`, `RedisExplicitReauthenticationStore.cs` | Persistencia de Identity, logout best-effort y marca de login explícito. |
| Contratos | `IActiveOrderReader`, `IAccountDeletionCatalog`, `IAccountDeletionMedia` | Consultar pedidos, pausar productos y registrar purga de assets sin cruzar colecciones. |
| Media outbox | `MediaDeletionOutbox.cs`, `MongoMediaRepository.cs`, `S3MediaObjectStore.cs` | Eliminar staging/approved en S3 y marcar `mediaAssets` como `Deleted` de forma reintentable. |
| Operation store | `MongoAccountDeletionOperationStore.cs` | Persistir estado, etapa y prueba hasheada para recuperar la baja. |
| Recovery | `DeleteOwnAccountService.cs` | Reanudar etapas pendientes sin reutilizar access tokens. |
| Cross-module fence | `RedisAccountDeletionFence.cs`, `CreateOrderService.cs` | Serializar baja con reserva/creación de pedidos por usuario y vendedor. |

## Componentes reutilizables del Bloque 1

Identity reutiliza el guard JWT y la blacklist Redis; el fence Redis coordina
Identity/Orders y el almacén Mongo guarda operaciones recuperables. Los contratos
entre módulos impiden acceder a colecciones ajenas. No se introduce nueva
infraestructura por esta conciliación.

## Dependencias y bloqueos

| Gate | Tarea | Evidencia |
|---|---|---|
| DEC-003 y AC-007 | DEV-API005-01/02/03/04 | Decision aprobada; contratos minimos publicados. |
| Orders, Catalog y API-003 | DEV-API005-03/04 | Interfaces y pruebas aisladas. |
| Docker/Testcontainers | DEV-API005-04/07 | Registrar resultados fechados de integración, seguridad y dispatcher Media con dependencias aisladas; no se acredita AWS real. |
| BR-011 / DEC-003 | Seguimiento del equipo | Resolver anonimización de datos compartidos y destino definitivo de productos `Paused` con los módulos dueños. |

## Archivos que se crearán o modificarán cuando corresponda

Inventario de archivos existentes; **no** es autorización de nuevas modificaciones de código.

| Ruta | Cambio |
|---|---|
| `Modules/Identity/Controllers/AccountDeletionController.cs` | DELETE autenticado y GET por prueba opaca. |
| `DeleteOwnAccountService.cs` | Coordinacion de baja. |
| `MongoUserRepositories.cs` | Anonimizacion CAS. |
| `Modules/Media/Infrastructure/MediaDeletionOutbox.cs` | Outbox idempotente, lease, reintentos y purga de assets; Media conserva su contrato dueño. |
| `tests/UtttGo.UnitTests/DeleteOwnAccountServiceTests.cs` | Orden, fallos e idempotencia. |
| `tests/UtttGo.IntegrationTests/` y `tests/UtttGo.SecurityTests/` | Evidencia con Mongo/Redis aislados cuando Docker este disponible. |

## Orden de implementación

Orden histórico conservado: política DEC-003 → servicio y CAS → contratos
Orders/Catalog/Media → operación persistente y worker → seguridad y fence →
pruebas de fallo, recuperación y consulta. Los estados históricos DEV-API005-01..10
y las verificaciones aún pendientes constan en [task](task.md).

## Estrategia de pruebas

Unitarias: `DeleteOwnAccountServiceTests` (reautenticación, fallos, concurrencia);
endpoint con dobles: `DeleteOwnAccountEndpointTests`; seguridad:
`DeleteOwnAccountSecurityTests`; E2E local con MongoDB, Redis y LocalStack:
`EndToEnd/AccountDeletionJourneyTests`. La existencia de pruebas no acredita
que se hayan ejecutado en este corte. Para cerrar los gates se requieren
ejecuciones fechadas y resultados individuales, sin acceder a producción.

## Seguridad, errores y observabilidad

El cliente no decide identidad, estado ni referencias. El error usa el contrato unico con `correlationId`; no se registran PII, tokens, pruebas ni secretos. Redis es fail-closed para la revocacion y para el fence. La consulta de estado valida la prueba hasheada y no requiere el JWT revocado; devuelve el estado del outbox Media sin exponer propietario ni claves S3.

## Criterios de cierre técnico

DEL-01..07 con pruebas de comprador, vendedor, pedidos activos, repetición, outbox, fence y fallos parciales; build, formato y las tres suites verdes **fechadas para este corte**. La revocación global Supabase sigue best-effort sin persistir tokens; la evidencia S3 requiere doble/emulador no productivo. Las suites de integración y seguridad deben ejecutarse con Docker Engine activo. La aprobación de decisiones de datos compartidos corresponde al equipo.
