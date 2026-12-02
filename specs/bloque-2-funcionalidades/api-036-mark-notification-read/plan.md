# API-036 - Plan de implementación

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

API-036 implementa solamente el PATCH propio definido en su spec.

## Arquitectura existente

Se reutilizan la colección, documento, DTO y repositorio de API-035.

## Componentes involucrados

Controller, validator de ObjectId, servicio, repositorio Mongo, gate Redis y
pruebas unitarias, de integración y seguridad.

## Secuencia técnica

Bearer -> perfil local -> estado activo -> rate limit -> validator -> update
atómico `_id + userId` -> respuesta estable.

## Componentes reutilizables del Bloque 1

Se reutilizan perfil autenticado, `ApiError`, `RedisRateLimiter`, `MongoStore`
y el pipeline de Notifications.

## Archivos que se crearán o modificarán cuando corresponda

Los archivos son los enumerados en la sección Diseño y las pruebas del módulo.

## Orden de implementación

Contrato -> validator/servicio -> update atómico -> controller/DI -> pruebas ->
snapshot.

## Dependencias y bloqueos

Depende de API-035 para colección, documento y DTO; no depende de FCM.

## Estrategia de pruebas

Unitarias con repositorio doble; integración MongoDB Testcontainers; seguridad
para token ausente y propietario ajeno; OpenAPI generado contra snapshot.

## Seguridad, errores y observabilidad

El mismo 404 se usa para ajeno/inexistente, sin acceso por ID solo y con
`correlationId` en errores.

## Criterios de cierre técnico

Build, format, unit, integration, security y snapshot verdes.

## Diseño

1. Reutilizar `NotificationResponse` y `INotificationRepository` de API-035.
2. Validar `notificationId` como ObjectId con FluentValidation.
3. Resolver el perfil autenticado y aplicar la política Redis
   `notification-read` antes de la actualización.
4. Ejecutar `MarkReadAsync(id, userId)` con filtro compuesto y `readAt` estable.
5. Mapear ausencia a `404 NOTIFICATION_NOT_FOUND` y registrar el servicio en
   el controller/DI.

## Pruebas

Las unitarias cubren éxito, repetición, ID ajeno/inexistente y fallos de
perfil/repositorio. Integración cubre persistencia e idempotencia. Seguridad
cubre ausencia de token y acceso entre dos usuarios. OpenAPI debe incluir
request body vacío, 200 y errores aprobados.
