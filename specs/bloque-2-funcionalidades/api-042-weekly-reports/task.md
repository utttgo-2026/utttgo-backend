# API-042 — Reportes semanales administrativos · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. Reporte semanal agregado consumiendo contratos de los módulos dueños; sin PII ni colecciones cruzadas. Los IDs DEV no renumeran TASK históricos.

## Tareas ejecutables sin cambiar contrato

DEV-API042-01 está cerrada por la ratificación del propietario: ventana móvil UTC de siete días, métricas y rol Admin quedan definidos en `spec.md`.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción exacta; resultado esperado; prueba/comando y evidencia | Estado |
|---|---|---|---|
| DEV-API042-01 · DOCUMENTAL definir alcance del reporte | API-042, RPTW-01/03/05 | Ventana `[now-7d,now)` UTC; pedidos, ingresos, top productos y reseñas nuevas; sin query ni PII. **Hecho**: `spec.md` actualizado y validado 2026-12-02. | DONE |
| DEV-API042-02 · IMPLEMENTACION contratos de métricas y servicio | API-042, RPTW-01/04/05; `src/UTTTGO.Api/Modules/Orders/…`, `src/UTTTGO.Api/Modules/Reviews/…`, `src/UTTTGO.Api/Modules/Admin/Application/WeeklyReportService.cs` | Contratos aggregate-only; Mongo usa pipelines server-side y Admin no accede colecciones dueñas. **Hecho**: unitarias e integración verdes 2026-12-02. | DONE |
| DEV-API042-03 · IMPLEMENTACION autorización y sin-PII | API-042, RPTW-02/05; `src/UTTTGO.Api/Modules/Admin/Controllers/AdminWeeklyReportController.cs`, `src/UTTTGO.Api/Program.cs` | Rol local Admin, rate limit distribuido y respuesta agregada sin PII. **Hecho**: seguridad y OpenAPI verdes 2026-12-02. | DONE |
| DEV-API042-04 · QA_TECNICA escenarios y fallos | API-042, RPTW-01..05; `tests/UtttGo.UnitTests/AdminModerationAndReportTests.cs`, `tests/UtttGo.IntegrationTests/AdminModerationReportEndpointTests.cs`, `tests/UtttGo.SecurityTests/AdminModerationReportSecurityTests.cs` | Pruebas de agregación, Admin-only, rate limit, dependencia caída y ausencia de PII. **Hecho**: suites Release 437/324/198 y OpenAPI 2026-12-02. | DONE |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md), tareas y [guía](../../../docs/sdd-guia-api-atomica.md); comprobar Git, elegir solo tarea cuyas dependencias y autorización estén cumplidas; no inferir aprobación por código o dobles.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API042-01 | DOCUMENTAL | DONE | NO | Métricas, ventana UTC móvil y autorización ratificadas | - | 2026-12-02 [spec](spec.md) resultado validado |
| DEV-API042-02 | IMPLEMENTACION | DONE | SI | Contratos Orders/Reviews y agregación Mongo implementados | DEV-API042-01 | 2026-12-02 [pruebas](../../../tests/UtttGo.IntegrationTests/AdminModerationReportEndpointTests.cs) resultado verde |
| DEV-API042-03 | IMPLEMENTACION | DONE | SI | Admin-only, rate limit y respuesta sin PII | DEV-API042-02 | 2026-12-02 [seguridad](../../../tests/UtttGo.SecurityTests/AdminModerationReportSecurityTests.cs) resultado verde |
| DEV-API042-04 | QA_TECNICA | DONE | SI | Escenarios funcionales, seguridad y OpenAPI | DEV-API042-02/03 | 2026-12-02 [evidencia](../../../docs/evaluation/test-results.md) resultado verde |
