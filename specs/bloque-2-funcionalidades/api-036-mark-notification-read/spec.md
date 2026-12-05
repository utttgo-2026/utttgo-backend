# API-036 - Marcar notificación propia como leída

Estado de aprobación de la ficha: APROBADA
Estado operativo: VERIFIED

## Identificación y autoridad

API-036 `PATCH /api/v1/notifications/{notificationId}/read`, módulo
Notifications. La autoridad es constitución -> esta ficha -> plan -> task; la
solicitud de implementación del propietario ratifica el contrato el
2026-12-02.

## Estado de aprobación

La ficha aprueba la actualización atómica por `_id + userId`, 404 uniforme e
idempotencia de `readAt`. No aprueba envío FCM ni cambios en otros módulos.

## Responsabilidad única

Marcar como leída una notificación propia sin alterar Orders, Chat, Users,
deviceTokens ni el estado del push.

## Fuentes consultadas

Constitución BR-008/009/011, contratos transversales, trazabilidad API-036 y
la ficha API-035 dueña de la colección y DTO compartido.

## Contrato aprobado

`PATCH /api/v1/notifications/{notificationId}/read` requiere Bearer válido y
body vacío. El backend deriva `userId` del perfil local y actualiza solamente
el documento cuyo `_id` y `userId` coinciden.

Respuesta `200`: el mismo `NotificationResponse` del listado, con `readAt`
establecido en UTC. Repetir la operación es idempotente: devuelve el documento
con su primera fecha `readAt` y no la reemplaza.

Si el ID no existe o pertenece a otro usuario, responde `404
NOTIFICATION_NOT_FOUND` sin revelar cuál condición ocurrió. Errores adicionales:
`400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `429 RATE_LIMITED` y `503
NOTIFICATION_UNAVAILABLE`, con `ApiError` y `correlationId`.

No envía FCM, no modifica Orders/Chat y no acepta identidad en body o query.

## Comportamiento implementado candidato

El servicio resuelve el perfil autenticado y el repositorio ejecuta una
actualización condicional con filtro de propietario.

## Funcionalidad requerida faltante

La emisión y retención de nuevas entradas de la bandeja quedan fuera de esta
ficha y requieren una tarea del publicador Notifications.

## Contrato de entrada/salida

La entrada es el ID de ruta y Bearer; el body está vacío. La salida es
`NotificationResponse` o `ApiError` con `correlationId`.

## Seguridad y validaciones

FluentValidation comprueba ObjectId. El predicado Mongo incluye usuario
derivado del perfil; un recurso ajeno o inexistente produce el mismo 404.
Redis rate limiting es fail-closed.

## Persistencia y concurrencia

La actualización es atómica en Mongo mediante el predicado `_id + userId`.
`readAt` se establece solo si era null; una repetición o carrera conserva la
primera fecha. La colección y el índice son los definidos por API-035.

## Escenarios Given/When/Then

| ID | Given | When | Then |
|---|---|---|---|
| NOTR-01 | Notificación propia no leída | PATCH read | Devuelve 200 y persiste readAt |
| NOTR-02 | PATCH repetido | PATCH read otra vez | Devuelve 200 con el mismo readAt |
| NOTR-03 | ID ajeno o inexistente | PATCH read | 404 y ningún registro ajeno cambia |
| NOTR-04 | Token ausente o inválido | PATCH read | 401 sin consultar por ID no autorizado |

## Trazabilidad RF/RNF/AC/T-AUTH/TASK

API-036 -> NOTR-01..04 -> DEV-API036-01..04. La evidencia de código y pruebas
queda en la task y el snapshot OpenAPI.

## Matriz de brechas

| Escenario | Brecha | Estado |
|---|---|---|
| NOTR-01..04 | Ninguna dentro del alcance de marcar leído | Cerrada |
| Emisión desde Orders/Chat | Fuera de alcance | Otra tarea |

## Evidencia con nivel y fecha

| Fecha | Nivel | Artefacto | Resultado |
|---|---|---|---|
| 2026-12-02 | Local | [task](task.md) y [OpenAPI](../../../docs/openapi/media-catalog-pr33.json) | Pruebas verdes |

## DRIFT y decisiones pendientes

No hay decisiones pendientes para el PATCH aprobado. La creación y retención
de notificaciones requiere una ficha posterior.

## Criterios de preparación para desarrollo

La ficha está READY: contrato, autorización por recurso, idempotencia, pruebas
y evidencia local están definidos.
