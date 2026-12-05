# API-003 — Cerrar sesión · plan

Estado de aprobación de la ficha: APROBADA por instrucción del propietario, 2026-11-21

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → plan → [task](task.md). Solo logout del JWT presentado; sesión Supabase/móvil es dependencia de decisión, no otro endpoint.

## Arquitectura existente

Dueño Identity. La ruta en `AuthController`, `LogoutService`, el gate JWT y el escritor `RedisJwtRevocationStore` existen en el corte actual. El plan histórico asumía que faltaban; la presencia de código no acredita cierre de pruebas ni resuelve el identificador de revocación diferente del `jti` exigido en el acta. No duplicar `users` ni repositorios de Sellers.

## Componentes involucrados

| Capa | Componente | Responsabilidad |
|---|---|---|
| Controller | `src/UTTTGO.Api/Modules/Identity/Controllers/AuthController.cs` | POST logout ya expuesto. |
| Aplicación | `src/UTTTGO.Api/Modules/Identity/Application/LogoutService.cs` | Valida token, coordina revocación e informa resultado; inspeccionar tratamiento del proveedor. |
| Infraestructura | `src/UTTTGO.Api/Modules/Identity/Infrastructure/RedisJwtRevocationStore.cs`, `Application/JwtRevocationIdentifier.cs` | Revocación compartida TTL hasta `exp`; `session_id`/`jti`/hash requiere conciliación con acta. |
| Proveedor | `ISupabaseSessionRevoker` | El servicio lo invoca; su alcance real y errores requieren prueba y acuerdo con Identity. |

## Secuencia técnica

Validar Bearer/JWT con gate compartido → escribir revocación Redis con `SET NX` y TTL hasta `exp` → responder `204` solo tras éxito; ante caída devolver `503` sin afirmar logout. No registrar tokens ni implementar refresh.

## Componentes reutilizables del Bloque 1

[Base](../../bloque-1-arquitectura/base-modular/spec.md), [errores](../../bloque-1-arquitectura/contratos-transversales/spec.md) y [Redis](../../bloque-1-arquitectura/redis-rate-limit-revocacion/spec.md). El escritor pertenece a Identity; política de validación compartida, sin tocar orden de middleware.

## Archivos que se crearán o modificarán cuando corresponda

| Brecha | Ruta | Cambio condicionado |
|---|---|---|
| LOG-01 | `src/UTTTGO.Api/Modules/Identity/Controllers/AuthController.cs`, `Application/LogoutService.cs`, `Infrastructure/RedisJwtRevocationStore.cs` | Archivos existentes; ratificar diferencia de identificador antes del cierre. |
| LOG-02/03 | `tests/UtttGo.UnitTests/LogoutServiceTests.cs`, `tests/UtttGo.IntegrationTests/LogoutEndpointTests.cs`, `tests/UtttGo.SecurityTests/LogoutSecurityTests.cs` | Pruebas existentes; falta evidencia individual fechada y prueba de la discrepancia `jti`. |

## Orden de implementación

DEV-API003-01 tiene autorización funcional fechada; DEV-API003-02 y 03 tienen código y pruebas presentes, pero falta acreditar el comportamiento aprobado y resultados individuales fechados. DEV-API003-04 permanece bloqueada hasta definir alcance de integración con móvil/proveedor; no se implementa refresh por inferencia. No crear alias.

## Dependencias y bloqueos

| Gate | Tarea | Evidencia |
|---|---|---|
| DF02-04, TASK-AUTH-003/025 | DEV-API003-01/02/04 | Acta Identity/móvil/seguridad con repetición, `jti` y refresh. |
| TASK-AUTH-007→008→010, DF02-08 | DEV-API003-02/03/04 | Contrato de ficha y gates colectivos identificables. |

## Estrategia de pruebas

Unitarias TTL hasta `exp`, repetición y excepciones; WebApplicationFactory + Redis aislado en integración para revocación compartida; seguridad JWT falso/expirado/sin `jti`, rate limit, fallo Redis y ausencia de secretos; Supabase simulado hasta acceso autorizado. Al ejecutar: `dotnet build UTTTGO.Backend.slnx -c Release --no-restore`, `dotnet format UTTTGO.Backend.slnx --verify-no-changes --no-restore` y tres proyectos `dotnet test` Release `--no-build`.

## Seguridad, errores y observabilidad

Contrato único con `correlationId`; Redis y auth fallan cerrado, sin JWT, `jti`, refresh ni PII en logs. No afirmar logout global por blacklist local.

## Criterios de cierre técnico

LOG-01..03 probados con evidencia fechada multi-réplica local y proveedor según acta; tests y formato verdes, ninguna credencial en diff; TASK-AUTH-025 se cierra aparte, no por redactar esta ficha.
