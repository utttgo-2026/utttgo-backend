# API-040 — Cambiar estado de cuenta de usuario · spec

Estado de aprobación de la ficha: APROBADA explícitamente para API-040 (registro 2026-11-25 en `memoria.md`).
Estado operativo: IMPLEMENTED_PENDING_VERIFICATION

## Identificación y autoridad

API-040 `PATCH /api/v1/admin/users/{userId}/status`, módulo `Admin`, según [trazabilidad](../../../docs/traceability.md), [phase-02](../../phase-02-auth-users/spec.md) (RF-08/09/14, T-AUTH-13, AC-005/AC-009) y la matriz de migración. [Constitución](../../../docs/constitution.md) → esta ficha → [plan](plan.md) → [task](task.md). La aprobación registrada en esta ficha ratifica el contrato y resuelve las decisiones abiertas; no cambia la constitución ni autoriza rutas adicionales.

Diseño consultado: [be-api-design](../../../skills/be-api-design.md), [be-architecture](../../../skills/be-architecture.md) y [be-memory](../../../skills/be-memory.md). DEC-018..021 permanecen vigentes.

## Estado de aprobación

API-040 queda aprobada explícitamente para suspender y reactivar cuentas existentes mediante una sola ruta administrativa. El actor debe ser `Admin` local y `Active`; no puede cambiar su propia cuenta. La ruta no cambia roles, no elimina cuentas, no lista usuarios y no usa `service_role` ni Admin API de Supabase.

La implementación existente se documenta como pendiente de verificación completa. La aprobación consta en [memoria](../../../memoria.md), sección «Aprobación API-040 2026-11-25»; no equivale a pruebas productivas.

## Responsabilidad única

Admin coordina la transición del estado de una cuenta distinta del actor.
Identity conserva la propiedad de `users` y la revocación de sesiones;
Notifications y Catalog operan sus propios recursos por contratos, no por
acceso cruzado a colecciones.

## Fuentes consultadas

[Memoria](../../../memoria.md) del 2026-11-25 y [trazabilidad](../../../docs/traceability.md);
[controlador](../../../src/UTTTGO.Api/Modules/Admin/Controllers/AdminUsersStatusController.cs),
[servicio](../../../src/UTTTGO.Api/Modules/Admin/Application/AdminUserStatusService.cs),
[contratos](../../../src/UTTTGO.Api/Modules/Admin/Contracts/AdminUserStatusContracts.cs),
[validador](../../../src/UTTTGO.Api/Modules/Admin/Validators/AdminUserStatusRequestValidator.cs),
[adaptadores](../../../src/UTTTGO.Api/Modules/Admin/Infrastructure/AdminUserStatusAdapters.cs),
[revocador](../../../src/UTTTGO.Api/Modules/Identity/Infrastructure/RedisAccountSessionRevoker.cs);
[unitarias](../../../tests/UtttGo.UnitTests/AdminUserStatusServiceTests.cs),
[endpoint](../../../tests/UtttGo.IntegrationTests/AdminUserStatusEndpointTests.cs) y
[seguridad](../../../tests/UtttGo.SecurityTests/AdminUserStatusSecurityTests.cs).

## Contrato aprobado

### Entrada y éxito

- `PATCH /api/v1/admin/users/{userId}/status` requiere Bearer JWT validado y perfil local `Admin`/`Active`.
- El cuerpo es cerrado y solo admite `{ "accountStatus": "Active" | "Suspended" }`; campos extra, ausentes o valores distintos producen `400 VALIDATION_ERROR`.
- El objetivo inexistente produce `404 USER_NOT_FOUND`.
- El objetivo igual al actor produce `409 ADMIN_SELF_STATUS_CHANGE_FORBIDDEN`.
- Cambiar a `Suspended` o `Active` responde `200` con `{ "userId": "string", "accountStatus": "Active" | "Suspended" }`.
- Suspender un usuario ya `Suspended` es idempotente y responde `200`; no repite revocación, eliminación de tokens, pausa de productos ni auditoría de mutación.
- Reactivar solo acepta `Active`. No reactiva productos pausados anteriormente.

Todos los errores usan el contrato constitucional con `correlationId`, `status`, `code`, `message` y `details`.

| Situación | HTTP/código |
|---|---|
| JWT ausente, inválido, expirado o revocado | `401 UNAUTHORIZED` |
| Actor sin rol `Admin` | `403 FORBIDDEN` |
| Actor no `Active` | `401 UNAUTHORIZED` |
| Self-target | `409 ADMIN_SELF_STATUS_CHANGE_FORBIDDEN` |
| Cuerpo inválido o cerrado violado | `400 VALIDATION_ERROR` |
| Usuario objetivo inexistente | `404 USER_NOT_FOUND` |
| Límite excedido | `429 RATE_LIMIT_EXCEEDED` |
| MongoDB, Redis, Identity, catálogo, tokens o auditoría no disponibles | `503 DEPENDENCY_UNAVAILABLE` |

## Comportamiento implementado candidato

`AdminUsersStatusController` expone PATCH; `AdminUserStatusService` autentica
al actor, verifica rol local y estado activo, rechaza self-target, consulta
objetivo, escribe el estado, revoca sesiones y elimina tokens al suspender,
pausa productos del vendedor y registra auditoría. La reactivación no reanuda
publicaciones. La inspección del código no acredita ejecución de los tests
ni atomicidad entre MongoDB, Redis y módulos: si falla un paso posterior a la
escritura, el servicio devuelve `503`, pero puede existir efecto parcial.

## Funcionalidad requerida faltante

No se reclama aquí una ruta adicional, eliminación de cuenta ni gestión de
roles. La verificación extremo a extremo y una estrategia de recuperación
ante efectos parciales requieren evidencia o decisión de los módulos dueños.

## Contrato de entrada/salida

Entrada JSON cerrado `{ "accountStatus": "Active" | "Suspended" }`,
`userId` de ruta y actor de JWT/perfil local. Éxito `200` con `userId` y
`accountStatus`; errores `400/401/403/404/409/429/503` definidos arriba.
No se modifica la respuesta HTTP para ajustarla a un plan histórico.

## Seguridad y validaciones

1. El backend valida identidad, blacklist Redis y perfil local; nunca toma roles o estado del JWT ni del cuerpo.
2. La suspensión actualiza el perfil local a `Suspended`, revoca todas las sesiones activas en Redis mediante `revoked:{session_id|jti|sha256}` con TTL hasta `exp`, elimina los `deviceTokens` del usuario y pausa los productos del vendedor, si aplica.
3. La reactivación actualiza el perfil local a `Active`, no revoca ni recrea sesiones y no reactiva productos pausados.
4. Login de una cuenta suspendida responde `403 ACCOUNT_SUSPENDED` y no emite sesión. Una sesión autenticada de cuenta suspendida responde `403 SESSION_ACCOUNT_SUSPENDED`; la consulta del perfil local ocurre antes de autorizar operaciones.
5. La auditoría se guarda en MongoDB, colección `adminUserStatusAuditLogs`, sin PII: `actorId`, `targetId`, `action`, estado previo/nuevo, `occurredAtUtc` UTC y `correlationId`. No se guardan tokens, credenciales ni payloads sensibles.
6. El rate limit es distribuido, `30` solicitudes por `60` segundos por administrador, con Redis. Redis no disponible implica fail-closed: `503`; si el fallo ocurre antes de la escritura de estado no hay mutación. La garantía aprobada de no dejar una transición parcial ante fallos posteriores a la escritura **no está demostrada** por la implementación actual; su recuperación y consistencia están pendientes de decisión del equipo.
7. La operación no usa `service_role`; las fronteras se mantienen mediante interfaces de Identity, Catalog y Notifications. No se cambia el orden del middleware.

La respuesta `200` solo se permite después de completar los efectos requeridos para la transición. Un fallo de dependencia produce `503`; el diseño no confirma una transición parcial como éxito.

## Escenarios Given/When/Then

| ID | Dado | Cuando | Entonces |
|---|---|---|---|
| ADMS-01 | Admin `Active` y objetivo existente distinto | Solicita `Suspended` | `200`; perfil local suspendido, sesiones revocadas, tokens eliminados, productos pausados y auditoría sin PII |
| ADMS-02 | Admin `Active` y objetivo suspendido | Repite `Suspended` | `200` idempotente, sin efectos secundarios repetidos |
| ADMS-03 | Admin `Active` y objetivo suspendido | Solicita `Active` | `200`; perfil activo, sin reactivación de productos |
| ADMS-04 | Actor apunta a sí mismo | Envía cualquier estado | `409 ADMIN_SELF_STATUS_CHANGE_FORBIDDEN`, sin escritura |
| ADMS-05 | Cuerpo con estado distinto de `Active`/`Suspended` o campos extra | Envía PATCH | `400 VALIDATION_ERROR`, sin escritura |
| ADMS-06 | Objetivo inexistente | Envía PATCH | `404 USER_NOT_FOUND` |
| ADMS-07 | Cuenta suspendida | Intenta login o usa sesión previa | `403 ACCOUNT_SUSPENDED` o `403 SESSION_ACCOUNT_SUSPENDED`; no se autoriza sesión/operación |
| ADMS-08 | Redis no disponible o 31.ª solicitud en 60 s | Envía PATCH | Contrato aprobado: `503 DEPENDENCY_UNAVAILABLE` o `429 RATE_LIMIT_EXCEEDED`, sin mutación parcial. Código observado: si el rechazo ocurre antes de escribir, no muta; un fallo de Redis en la revocación posterior a la escritura puede devolver `503` con estado ya modificado. No se considera cumplida la garantía contractual; recuperación/consistencia pendientes de decisión. |

## Trazabilidad RF/RNF/AC/T-AUTH/TASK

| Fuente | Escenarios |
|---|---|
| RF-08, RF-09, RF-14, AC-005, AC-009 | ADMS-01/02/03/07 |
| T-AUTH-13, CL-16 | ADMS-04/07 |
| Constitución §§ 4, 6, 14 y 15 | ADMS-01/04/05/08 |

La ficha es apta para mantener la implementación existente y verificarla; no declara verificación completa ni cierra gates de CI o pruebas externas. DEV-API040-01..05 permanecen con los estados de [task](task.md).

## Matriz de brechas

| Escenarios | Evidencia local | Brecha |
|---|---|---|
| ADMS-01..06 | Código y pruebas de servicio/endpoint presentes. | Sin ejecución individual fechada del SHA actual ni prueba de recuperación ante fallos parciales. |
| ADMS-07/08 | Código de sesión y rate limit; pruebas de seguridad presentes. | No hay curl autenticado ni pruebas productivas atribuibles a esta ficha. |

## Evidencia con nivel y fecha

No hay registro `Verificado` todavía. La implementación se encuentra documentada como pendiente de verificación completa: falta ejecutar el curl autenticado y las pruebas identificadas para ADMS-01..08 en entorno no productivo, con MongoDB/Redis y dobles de Supabase/servicios externos. La inspección de archivos reales anterior solo establece presencia de rutas, contratos y adaptadores; no acredita comportamiento extremo a extremo.

El registro [memoria](../../../memoria.md) 2026-11-25 documenta la aprobación
del contrato; [resultados](../../../docs/evaluation/test-results.md) del
2026-12-02 describen suites agregadas de otro corte, no evidencia individual
fechada para ADMS-01..08.

## DRIFT y decisiones pendientes

El [plan](plan.md) y [task](task.md) históricos decían `PENDIENTE` y que el
endpoint no existía; los reemplazó la aprobación explícita del 2026-11-25
registrada en memoria y el código presente. Sigue pendiente reconciliar la
promesa de «sin mutación parcial» con la secuencia real del servicio: la
escritura ocurre antes de revocación, limpieza de tokens, pausa y auditoría,
sin transacción compartida. Equipo Admin/Identity/Catalog/Notifications debe
aprobar recuperación/idempotencia o limitar la garantía; no se modifica el
contrato por inferencia.

## Criterios de preparación para desarrollo

La aprobación funcional existente no autoriza afirmar `VERIFIED` ni cierra
tareas sin evidencia individual fechada. Para cambios técnicos futuros:
decisión de consistencia entre módulos, pruebas aisladas con resultados por
escenario, revisión de seguridad y actualización del plan/tareas.
