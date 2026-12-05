# API-035 - Plan de implementación

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

API-035 implementa solamente el GET propio definido en su spec.

## Arquitectura existente

Notifications ya posee deviceTokens y outbox; la bandeja usa una colección
separada `notifications` y no comparte repositorios de otros módulos.

## Componentes involucrados

Controller, contratos, validator, servicio, repositorio Mongo, índice hosted
service, gate Redis y pruebas de las tres suites.

## Secuencia técnica

Bearer -> perfil local -> estado activo -> rate limit Redis -> validator ->
consulta Mongo filtrada por usuario -> DTO paginado.

## Componentes reutilizables del Bloque 1

Se reutilizan `IAuthenticatedLocalProfileReader`, `ApiError`,
`RedisRateLimiter`, `MongoStore` y las convenciones de paginación.

## Archivos que se crearán o modificarán cuando corresponda

Los archivos son los enumerados en la sección Diseño y sus pruebas asociadas.

## Orden de implementación

Contrato -> persistencia/índice -> servicio/validator -> controller/DI ->
pruebas -> snapshot.

## Dependencias y bloqueos

API-036 comparte el repositorio y DTO; Orders/Chat no bloquean la lectura.

## Estrategia de pruebas

Unitarias con dobles; integración con MongoDB Testcontainers; seguridad con
WebApplicationFactory; OpenAPI generado contra snapshot.

## Seguridad, errores y observabilidad

404/401/429/503 siguen el contrato único, sin PII ni tokens en logs; el filtro
de propietario se ejecuta en Mongo.

## Criterios de cierre técnico

Build, format, unit, integration, security y snapshot verdes.

## Diseño

1. Añadir contratos de elemento y página, más validador FluentValidation para
   `page`, `pageSize` y `unread`.
2. Añadir `INotificationRepository` con consulta por `userId`, filtro unread,
   orden `createdAt/_id` y `CountDocuments`/`Find` paginados.
3. Añadir `ListNotificationsService` para resolver el perfil autenticado,
   comprobar estado activo y aplicar la política Redis `notification-read`.
4. Ampliar `NotificationsController` y registrar DI, opciones y rate limit.
5. Crear el índice Mongo compuesto de `notifications` junto con los índices
   existentes del módulo.

## Archivos previstos

- `Modules/Notifications/Contracts/NotificationContracts.cs`
- `Modules/Notifications/Validators/NotificationsQueryValidator.cs`
- `Modules/Notifications/Application/NotificationService.cs`
- `Modules/Notifications/Infrastructure/MongoNotificationRepository.cs`
- `Modules/Notifications/Infrastructure/NotificationInfrastructure.cs`
- `Modules/Notifications/Controllers/NotificationsController.cs`
- `src/UTTTGO.Api/Program.cs` y `appsettings.json`
- Unitarias, integración y seguridad del módulo.

## Reglas de prueba

Las unitarias usan repositorios y perfiles dobles. Las pruebas de integración
usan MongoDB/Redis aislados por Testcontainers o dobles existentes, si el
arnés local ya los abstrae; no se usa Atlas ni FCM real. Seguridad cubre token
ausente y aislamiento de usuario. El snapshot OpenAPI se regenera y se revisa
sin contratos no aprobados.
