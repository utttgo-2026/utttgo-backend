# Bandeja de notificaciones: persistencia y rutas de lectura · spec

Estado de aprobación de la ficha: **APROBADA** por el propietario (2026-12-09), incluidas las rutas `GET /api/v1/notifications/unread-count` y `POST /api/v1/notifications/read-all`.
Estado operativo: implementado localmente en la rama `feat/notifications-inbox-persistence`; **no** verificado en producción.

## Autoridad y alcance

- Amplía API-035 (`GET /api/v1/notifications`) y API-036 (`PATCH .../read`), ambas aprobadas.
- Implementa la tarea de emisión y retención de la bandeja que `api-036` y `phase-06-notifications-push` dejan fuera de su alcance.
- Añade dos rutas nuevas: `GET /api/v1/notifications/unread-count` y `POST /api/v1/notifications/read-all`. Según `AGENTS.md` § 4, cada ruta nueva requiere ficha aprobada; por eso esta ficha sigue en borrador.
- No cambia FCM, Orders ni el orden del middleware.

## Disparador

El procesador de Outbox de Notifications (`NotificationOutboxDispatcher`) lee `notificationOutbox`. Antes de cualquier trabajo de FCM, por cada elemento con:

- `eventType = order.status.changed`,
- `status` en `Accepted`, `InPreparation` o `Ready`,
- clave de idempotencia **sin** sufijo `:seller` (el destinatario es el comprador).

escribe un aviso en `notifications`. Otros estados, `order.created` y claves de vendedor no crean aviso.

| `status` | `eventType` del aviso | `title` | `body` |
|---|---|---|---|
| `Accepted` | `order.accepted` | Pedido aceptado | Tu pedido fue aceptado por el vendedor. |
| `InPreparation` | `order.in_preparation` | Pedido en preparación | Tu pedido se está preparando. |
| `Ready` | `order.ready` | Pedido listo | Tu pedido está listo para recoger. |

Si la escritura falla, el elemento se reprograma con el mismo backoff que los fallos transitorios de push. La ausencia de device tokens o un fallo de FCM **no** impiden el aviso.

## Documento `notifications`

Campos: `_id`, `userId`, `eventType`, `title`, `body`, `data` (`eventType`, `orderId`, `status`, `eventId`), `createdAt` (UTC), `readAt` (nullable), y los nuevos `eventId`, `orderId`, `orderStatus`.

- `eventId` es la clave de idempotencia del Outbox (`order.status.changed:{orderId}:{status}`).
- Documentos anteriores a esta entrega no tienen `eventId`; no se reescriben.

## Índices

| Nombre | Claves | Opciones | Justificación |
|---|---|---|---|
| `userId_createdAt_desc` | `userId: 1, createdAt: -1` | — | Listado paginado propio (existente) |
| `userId_eventId_unique` | `userId: 1, eventId: 1` | único, parcial (`eventId` existe) | Deduplicación del aviso por usuario y evento |
| `userId_readAt` | `userId: 1, readAt: 1` | — | Contador de no leídas y marcado masivo |

## Idempotencia

- La escritura es un `UpdateOne` con upsert sobre `(userId, eventId)`; los campos se fijan con `SetOnInsert`.
- Si dos dispatchers o un reproceso compiten y el índice único rechaza el segundo insert (`E11000`), se trata como éxito.
- Un reproceso del mismo elemento del Outbox no crea un segundo aviso.

## Contratos HTTP

### `GET /api/v1/notifications` (API-035, ampliada)

Parámetros sin cambios: `page` (≥1, default 1), `pageSize` (1..`Notifications:PageSizeMax`, default 20), `unread` (booleano opcional).

Respuesta `200`: `items`, `page`, `pageSize`, `totalCount` y **`unreadCount`** (nuevo; no leídas del usuario, independiente de `unread`). Cada elemento de `items` incluye los campos de `NotificationResponse` más `eventId`, `orderId`, `orderStatus` (nullables) e `isRead` (derivado de `readAt`).

### `PATCH /api/v1/notifications/{notificationId}/read` (API-036, sin cambios de ruta)

Respuesta `200` con `NotificationResponse` ampliada. Propiedad por filtro en Mongo: un aviso ajeno o inexistente responde `404 NOTIFICATION_NOT_FOUND`.

### `GET /api/v1/notifications/unread-count` (nueva)

Respuesta `200`: `{ "unreadCount": number }`.

### `POST /api/v1/notifications/read-all` (nueva)

Sin body. Respuesta `200`: `{ "updatedCount": number, "unreadCount": number }`. Marca solo documentos del usuario autenticado con `readAt == null`.

### Errores

`400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 ACCOUNT_NOT_ACTIVE`, `404 NOTIFICATION_NOT_FOUND` (solo PATCH), `429 RATE_LIMITED`, `503 NOTIFICATION_UNAVAILABLE`. Todos con el contrato `ApiError` y `correlationId`.

Orden de comprobación en las cuatro rutas, igual que API-035/036: sesión → cuenta `Active` → límite de tasa Redis (fail-closed) → operación.

## Privacidad y seguridad

- El `userId` sale del perfil local autenticado, nunca de la petición.
- Los avisos no contienen nombre, teléfono, dirección, nota, token de entrega ni total.
- `read-all` y `PATCH` filtran por propietario en la consulta, no después de leer.

## Pruebas

| Caso | Tipo | Dónde |
|---|---|---|
| Mapeo de estados, descarte de claves `:seller`, `order.created`, destinatario vacío | Unitaria | `tests/UtttGo.UnitTests/NotificationInboxTests.cs` |
| Conteo y marcado masivo limitados al perfil autenticado; cuenta inactiva y límite de tasa sin tocar el repositorio | Unitaria | `NotificationInboxTests.cs` |
| `Accepted` se guarda sin device tokens | Integración (Mongo real) | `tests/UtttGo.IntegrationTests/NotificationInboxIntegrationTests.cs` |
| `InPreparation` y `Ready` se guardan aunque FCM falle transitoriamente | Integración | `NotificationInboxIntegrationTests.cs` |
| `Delivered` y claves de vendedor no crean aviso | Integración | `NotificationInboxIntegrationTests.cs` |
| Reproceso y escritura concurrente no duplican | Integración | `NotificationInboxIntegrationTests.cs` |
| Redespacho de un elemento del Outbox no duplica | Integración | `NotificationInboxIntegrationTests.cs` |
| `read-all` y conteo solo afectan al propietario | Integración | `NotificationInboxIntegrationTests.cs` |
| `unread-count` y `read-all` sin Bearer → `401` | Seguridad | `tests/UtttGo.SecurityTests/NotificationSecurityTests.cs` |
| Snapshot OpenAPI incluye las dos rutas nuevas | Integración | `tests/UtttGo.IntegrationTests/MediaCatalogOpenApiSnapshotTests.cs` (`docs/openapi/media-catalog-pr33.json`) |

## Fuera de alcance

- Retención o purga del historial: no se define; pendiente de decisión.
- Avisos para vendedores y estados `Delivered`, `Rejected`, `CancelledByBuyer`.
- SignalR o cualquier canal en tiempo real.

## Preguntas abiertas para el propietario

1. Retención del historial (pendiente). Aprobación de la ficha: resuelta.
2. ¿Retención del historial de avisos? Hoy no tiene TTL.
3. ¿Los avisos de `Delivered` deben entrar en la bandeja en una fase posterior?
