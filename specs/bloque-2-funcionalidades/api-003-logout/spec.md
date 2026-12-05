# API-003 — Cerrar sesión · spec

Estado de aprobación de la ficha: APROBADA por instrucción del propietario, 2026-11-21
Estado operativo: IMPLEMENTED_PENDING_VERIFICATION

## Identificación y autoridad

API-003 `POST /api/v1/auth/logout` según [trazabilidad](../../../docs/traceability.md) y [fase 02](../../phase-02-auth-users/spec.md). [Constitución](../../../docs/constitution.md) → esta ficha → [plan](plan.md) → [task](task.md). Cotejo directo con Excel pendiente de fuente en este worktree.

## Estado de aprobación

RF-10, BR de revocación y fallo cerrado son obligatorios. La instrucción del propietario ratifica `204` sin cuerpo, `401` para token ausente/inválido/expirado/revocado, `503` ante Redis indisponible, revocación por `jti` hasta `exp` y sin refresh token en el body.

## Responsabilidad única

Revocar la sesión presentada, al menos el JWT actual hasta `exp`; no realiza login (API-002), no borra cuenta (API-005), no implementa recuperación de contraseña ni sustituye el borrado de credenciales/caché del móvil.

## Fuentes consultadas

| Fuente | ID original | Alcance y límite |
|---|---|---|
| [Constitución](../../../docs/constitution.md) | blacklist JWT, BR-013 | `revoked:{jti}` hasta `exp`, Redis fail-closed. |
| [Fase 02](../../phase-02-auth-users/spec.md), [tareas](../../phase-02-auth-users/task.md) | RF-10, AC-006/010, T-AUTH-04/05/16, TASK-AUTH-003/025 | PDF profesor §§ 10/16; ejemplos de HTTP y refresh no ratificados; sin HU/UI/PB inequívocos. |
| [Trazabilidad](../../../docs/traceability.md), [decisiones](../../../docs/decisiones-pendientes-fase-02.md) | API-003, DF02-04/08 | Gate de sesiones y aprobación. |

## Contrato aprobado

| Regla | Autoridad | Límite |
|---|---|---|
| Revocar `jti` del JWT hasta `exp`, en Redis compartido | Constitución § 3/6, RF-10 | No revoca por sí solo refresh tokens en Supabase. |
| Redis indisponible: no confirmar logout (`503`) | Constitución § 6.1, AC-006 y aprobación 2026-11-21 | Resultado de pruebas individuales pendiente. |

## Comportamiento implementado candidato

[`AuthController.cs`](../../../src/UTTTGO.Api/Modules/Identity/Controllers/AuthController.cs) expone la acción logout. [`LogoutService.cs`](../../../src/UTTTGO.Api/Modules/Identity/Application/LogoutService.cs) valida el JWT mediante el gate compartido y [`RedisJwtRevocationStore.cs`](../../../src/UTTTGO.Api/Modules/Identity/Infrastructure/RedisJwtRevocationStore.cs) escribe la revocación con TTL hasta `exp`. [`JwtRevocationIdentifier.cs`](../../../src/UTTTGO.Api/Modules/Identity/Application/JwtRevocationIdentifier.cs) prefiere `session_id`, luego `jti`, y finalmente SHA-256 del token: esta diferencia con el `jti` obligatorio ratificado queda abierta para decisión, no se declara cumplimiento. Después de la revocación local, `LogoutService` llama a [`SupabaseSessionRevoker`](../../../src/UTTTGO.Api/Modules/Identity/Infrastructure/SupabaseSessionRevoker.cs), que **intenta** `POST /auth/v1/logout?scope=global` con el token presentado; si faltan opciones, falla el transporte o Supabase responde con error, registra el tipo de fallo y no acredita una revocación global efectiva. El intento no garantiza que se invaliden los refresh tokens.

## Funcionalidad requerida faltante

No se implementa una ruta backend de refresh ni se garantiza revocación global efectiva de Supabase. Se intenta una llamada global de logout según el adaptador, pero no se verifica su éxito de extremo a extremo; la app móvil conserva la responsabilidad de retirar sus credenciales locales. La decisión histórica de exigir `jti` sigue vigente y no se sustituye por los identificadores alternativos observados sin ratificación.

## Contrato de entrada/salida

| Elemento | Ratificado 2026-11-21 | Contraste histórico/implementado | Pendiente |
|---|---|---|---|
| Entrada | Bearer JWT validado (firma, issuer, audience, `exp`, `jti`); sin body ni refresh | El candidato previo ofrecía body `refreshToken`; el código usa `session_id`/`jti`/hash como identificador | Resolver conflicto del identificador con Identity/Seguridad; sin añadir body. |
| Éxito | Revocación hasta expiración; `204` sin cuerpo | El candidato previo admitía repetición idempotente `204`; el código rechaza repetición | Evidencia fechada, multi-réplica y alcance de Supabase/móvil; no prometer logout global. |
| Error | `401` ante token inválido/revocado o repetido; `503` si Redis falla; error con `correlationId` | Antes se etiquetaban estos HTTP «por ratificar» | Pruebas individuales de proveedor caído y token sin `jti`; conservar el drift hasta decisión. |

## Seguridad y validaciones

Usar [contratos](../../bloque-1-arquitectura/contratos-transversales/spec.md) y [Redis](../../bloque-1-arquitectura/redis-rate-limit-revocacion/spec.md): comprobar JWT antes de escribir `revoked:{jti}`, TTL hasta `exp` (no indefinido), fail-closed en las dos réplicas; rate limit distribuido, no registrar token/jti/refresh ni cambiar middleware. Sin fallback de sesión alternativo aprobado para token sin `jti`.

## Escenarios Given/When/Then

| ID local | Dado | Cuando | Entonces | RF/AC | Prueba/pendiente | Autorización |
|---|---|---|---|---|---|---|
| LOG-01 | JWT vigente con `jti` | POST logout | Se revoca hasta `exp`; nueva solicitud en otra réplica no entra | RF-10, AC-006 | Unit e integración Redis compartido por crear | Regla aprobada; endpoint bloqueado |
| LOG-02 | JWT inválido o Redis caído | POST logout | No se confirma revocación ni se abre acceso | T-AUTH-04/16 | Seguridad por crear | HTTP pendiente |
| LOG-03 | JWT ya revocado o refresh emitido | Repite logout/renueva | No puede recuperar acceso según política futura | TASK-AUTH-003/025 | Pruebas multi-réplica/Supabase pendientes | DF02-04 |

## Trazabilidad RF/RNF/AC/T-AUTH/TASK

| IDs originales | Fuente | Escenario | Tarea DEV |
|---|---|---|---|
| RF-10, AC-006, T-AUTH-04/05/16 | [Fase 02](../../phase-02-auth-users/spec.md) | LOG-01/02 | DEV-API003-02/03 |
| AC-010, TASK-AUTH-003/025 | [Fase 02 tareas](../../phase-02-auth-users/task.md) | LOG-03 | DEV-API003-01/04 |

## Matriz de brechas

| Escenario | Clasificación | Brecha | Tarea/decisión |
|---|---|---|---|
| LOG-01 | IMPLEMENTADO_PENDIENTE_VERIFICACION | Ruta y revocador presentes; `session_id`/hash fallback contradice requisito `jti` del acta | DEV-API003-02 |
| LOG-02 | IMPLEMENTADO_PENDIENTE_VERIFICACION | Tests de seguridad presentes; ejecución individual fechada y caso sin `jti` pendientes | DEV-API003-03 |
| LOG-03 | PARCIAL | No se implementa refresh; repetición se rechaza por gate. Confirmar integración móvil y discrepancia con decisiones históricas | DEV-API003-01/04; DF02-04 |

## Evidencia con nivel y fecha

| Fecha | Nivel | Artefacto | No acredita |
|---|---|---|---|
| 2026-11-13 | Inspección documental | `AuthController.cs` sin POST logout; fase 02 RF-10 | Revocación escrita, Supabase o multi-réplica. |

El registro de [memoria](../../../memoria.md) del 2026-11-21 conserva la
aprobación funcional del logout; el código y [pruebas de seguridad](../../../tests/UtttGo.SecurityTests/LogoutSecurityTests.cs)
existen en esta rama, sin que esta inspección acredite una ejecución nueva
o revocación efectiva multi-réplica.

## DRIFT y decisiones pendientes

| ID | Fuente | Alternativas | Impacto/tareas | Autoridad necesaria |
|---|---|---|---|---|
| DF02-04, TASK-AUTH-003 | [Decisiones](../../../docs/decisiones-pendientes-fase-02.md) | Refresh en body o gestionado por cliente/Supabase; repetición | DEV-API003-01/02/04 | Identity, móvil y seguridad: acta de sesiones/HTTP. |
| TASK-AUTH-007→008→010 | [Fase 02](../../phase-02-auth-users/task.md) | No suplir aprobación colectiva con código | DEV-API003-02/03/04 | Equipo/delegación con aprobación identificable. |
| `jti` frente a `session_id`/hash | [Identificador implementado](../../../src/UTTTGO.Api/Modules/Identity/Application/JwtRevocationIdentifier.cs) y [memoria](../../../memoria.md) 2026-11-21 | Exigir `jti` o autorizar identificadores alternativos | DEV-API003-02/03 | Identity/Seguridad: decisión explícita; no reinterpretar la ratificación. |

## Criterios de preparación para desarrollo

Alcance: logout completo, estado [BLOCKED](../../../docs/sdd-guia-api-atomica.md#estados-operativos). Cerrar DF02-04, contrato y gates antes de ejecutar DEV técnicos; aceptación: revocación efectiva entre réplicas, fallo Redis cerrado, renovación y repetición resueltas sin secretos ni pruebas en producción.
