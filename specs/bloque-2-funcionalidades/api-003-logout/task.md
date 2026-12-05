# API-003 — Cerrar sesión · task

Estado de aprobación de la ficha: APROBADA por instrucción del propietario, 2026-11-21

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. No implementar hasta contrato/gates; DEV no equivale a TASK-AUTH-025.

## Tareas ejecutables sin cambiar contrato

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API003-01 · DOCUMENTAL resolver sesiones | RF-10, LOG-03; `spec.md`, `plan.md`, `task.md` | **Hecho**: la instrucción del 2026-11-21 ratificó Bearer sin body, `204`, `401`, `503`, repetición rechazada y sin refresh; [memoria](../../../memoria.md) conserva la decisión, no prueba el comportamiento actual. | DONE |

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API003-02 · IMPLEMENTACION revocar JWT | RF-10, LOG-01; `AuthController.cs`, `LogoutService.cs`, adaptador Redis y DI de Identity | Evidencia pendiente: el código ya expone la ruta y revoca el token; cotejar `jti` obligatorio con el fallback de `JwtRevocationIdentifier`, antes de acreditar el cierre. Históricamente IN_PROGRESS; **BLOCKED** para cierre. | BLOCKED |
| DEV-API003-03 · QA_TECNICA fallo cerrado | AC-006, LOG-01/02; `LogoutEndpointTests.cs`, `LogoutSecurityTests.cs` | Evidencia pendiente: tests presentes para sesión y Redis caído; ejecutar y registrar resultados fechados antes de cierre. Históricamente PENDING; **BLOCKED** para cierre. | BLOCKED |
| DEV-API003-04 · INTEGRACION refresh según acta | TASK-AUTH-003, LOG-03; `LogoutService.cs`, adaptador Supabase si se aprueba, `LogoutServiceTests.cs` | Tras DEV-API003-01/02 y decisión sobre refresh: implementar solo opción ratificada; simular proveedor caído/repetición y probar que no se renueva acceso. **Hecho**: pruebas fechadas y contrato móvil coordinado, sin tokens en logs ni pruebas productivas. | BLOCKED |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md); verificar gates antes de cada cambio; usar servicios no productivos; registrar comandos y fecha sin secretos.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API003-01 | DOCUMENTAL | DONE | NO | Aprobación funcional del propietario 2026-11-21 | - | 2026-11-21: [memoria](../../../memoria.md), artefacto de decisión funcional de logout; no acredita pruebas. |
| DEV-API003-02 | IMPLEMENTACION | BLOCKED | SI | Gate: conciliar `jti` obligatorio y revocador actual con Identity | DEV-API003-01 | Implementación presente; falta evidencia individual y decisión de drift. |
| DEV-API003-03 | QA_TECNICA | BLOCKED | SI | Gate: ejecución fechada y autorización de pruebas aisladas | DEV-API003-02 | Pruebas presentes; resultado individual pendiente. |
| DEV-API003-04 | INTEGRACION | BLOCKED | SI | Pendiente: DF02-04, TASK-AUTH-003 y autorización de integración | DEV-API003-01, DEV-API003-02 | PENDIENTE |
