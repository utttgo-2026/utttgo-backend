# API-035 - Listar notificaciones propias

Estado de aprobación de la ficha: APROBADA
Estado operativo: VERIFIED

## Identificación y autoridad

API-035 `GET /api/v1/notifications`, módulo Notifications. La autoridad es
constitución -> esta ficha -> plan -> task; la solicitud de implementación del
propietario ratifica el contrato el 2026-12-02.

## Estado de aprobación

La ficha aprueba DTO, filtros, paginación, propiedad server-side, errores,
persistencia Mongo e índice descritos abajo. No aprueba nuevos endpoints de
escritura ni cambios en FCM.

## Responsabilidad única

Leer la bandeja propia paginada. GET no envía FCM, no marca como leída y no
accede a colecciones de Orders, Chat o Users.

## Fuentes consultadas

Constitución BR-008/009/011, contratos transversales, trazabilidad API-035 y
las fichas API-036/API-005. Los límites de esta ficha prevalecen sobre
propuestas históricas no aprobadas.

## Contrato aprobado

`GET /api/v1/notifications` requiere Bearer válido y devuelve únicamente las
notificaciones cuyo `userId` coincide con el perfil local autenticado.

Query parameters:

- `page`, entero >= 1, default `1`.
- `pageSize`, entero >= 1, default `20`, máximo `Notifications:PageSizeMax`
  (default `50`).
- `unread`, booleano opcional; `true` filtra `readAt == null`.

Respuesta `200`:

```json
{
  "items": [
    {
      "notificationId": "665f1d408b3f2a0012ab34ce",
      "eventType": "order.status.changed",
      "title": "Actualización de pedido",
      "body": "Tu pedido está listo para recoger.",
      "data": { "orderId": "order-1", "status": "Ready" },
      "createdAt": "2026-12-02T12:00:00Z",
      "readAt": null
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

Los elementos se ordenan por `createdAt` descendente y `_id` descendente como
desempate determinista. Las fechas son UTC. El backend no expone tokens FCM,
credenciales, `userId` ni datos privados de otro módulo.

Errores: `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `429 RATE_LIMITED` y
`503 NOTIFICATION_UNAVAILABLE`, todos con el contrato `ApiError` y
`correlationId` del proyecto.

## Persistencia y seguridad

Notifications es dueño de la colección MongoDB `notifications`:

- `userId: string`.
- `eventType`, `title`, `body`, `data` y `createdAt` UTC.
- `readAt: DateTime?`, inicialmente null.
- `_id` ObjectId serializado como string.

Índice obligatorio: `{ userId: 1, createdAt: -1 }`, con `_id` como desempate
de consulta. El filtro por usuario se aplica en Mongo antes de paginar; nunca se
acepta `userId` desde query o body. Redis rate limiting es fail-closed con la
política `notification-read` y la autenticación/blacklist sigue las reglas
vigentes.

GET no envía FCM ni modifica notificaciones.

## Comportamiento implementado candidato

La implementación prevista por esta ficha se materializa en el módulo
Notifications, con repositorio Mongo y servicio que resuelve el usuario desde
el perfil autenticado.

## Funcionalidad requerida faltante

No forma parte de esta tarea la creación de nuevas entradas desde eventos de
Orders/Chat; el publicador existente debe evolucionar en una tarea separada.

## Contrato de entrada/salida

La entrada es query paginada y el Bearer del request. La salida es
`NotificationListResponse`; todos los errores usan `ApiError`.

## Seguridad y validaciones

FluentValidation aplica página, tamaño máximo e ID. El filtro de `userId` se
deriva server-side antes de contar y paginar; Redis rate limiting es
fail-closed.

## Escenarios Given/When/Then

| ID | Given | When | Then |
|---|---|---|---|
| NOTL-01 | Dos usuarios con notificaciones propias | GET autenticado | Solo aparecen las del usuario autenticado, ordenadas desc |
| NOTL-02 | Más de una página | GET con page/pageSize | Devuelve items, page, pageSize y totalCount |
| NOTL-03 | Hay leídas y no leídas | GET `unread=true` | Solo devuelve `readAt == null` |
| NOTL-04 | Token ausente, inválido o Redis/Mongo no disponible | GET | Error único sin fuga de datos |

## Trazabilidad RF/RNF/AC/T-AUTH/TASK

API-035 -> NOTL-01..04 -> DEV-API035-01..04. La evidencia de código y pruebas
queda en la task y el snapshot OpenAPI.

## Matriz de brechas

| Escenario | Brecha | Estado |
|---|---|---|
| NOTL-01..04 | Ninguna dentro del alcance de lectura | Cerrada |
| Emisión desde Orders/Chat | Fuera de alcance | Otra tarea |

## Evidencia con nivel y fecha

| Fecha | Nivel | Artefacto | Resultado |
|---|---|---|---|
| 2026-12-02 | Local | [task](task.md) y [OpenAPI](../../../docs/openapi/media-catalog-pr33.json) | Pruebas verdes |

## DRIFT y decisiones pendientes

No hay decisiones pendientes para estos dos endpoints. La persistencia de
eventos nuevos y retención de notificaciones requiere una ficha posterior.

## Criterios de preparación para desarrollo

La ficha está READY: contrato, seguridad, persistencia, pruebas y evidencia
local están definidos.
