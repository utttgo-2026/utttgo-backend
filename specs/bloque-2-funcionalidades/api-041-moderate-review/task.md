# API-041 — Moderar reseña · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. Mutación vía contrato del dueño de Reviews; sin crear/editar reseñas ni moderar imágenes. Los IDs DEV no renumeran TASK históricos.

## Tareas ejecutables sin cambiar contrato

DEV-API041-01 está cerrada por la ratificación del propietario: estados, DTO, CAS, auditoría y códigos quedan definidos en `spec.md`.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción exacta; resultado esperado; prueba/comando y evidencia | Estado |
|---|---|---|---|
| DEV-API041-01 · DOCUMENTAL definir contrato de moderación | API-041, ADMR-01/02/04 | Estados `APPROVED`/`REJECTED`/`HIDDEN`, `{status,version}`, CAS y auditoría ratificados. **Hecho**: `spec.md` actualizado y validado 2026-12-02. | DONE |
| DEV-API041-02 · IMPLEMENTACION contrato de Reviews y endpoint | API-041, ADMR-01/02/04; `src/UTTTGO.Api/Modules/Reviews/…`, `src/UTTTGO.Api/Modules/Reviews/Controllers/AdminReviewsController.cs`, `src/UTTTGO.Api/Program.cs` | Reviews publica el contrato; Admin expone PATCH sin colecciones cruzadas. **Hecho**: `AdminModerationReportEndpointTests.cs` cubre transición y conflicto 2026-12-02. | DONE |
| DEV-API041-03 · IMPLEMENTACION auditoría y guardas | API-041, ADMR-03/05; `src/UTTTGO.Api/Modules/Reviews/Application/ModerateReviewService.cs`, `src/UTTTGO.Api/Modules/Reviews/Infrastructure/MongoReviewModerationAudit.cs` | Rol Admin local, rate limit distribuido, CAS y auditoría actor/UTC. **Hecho**: `AdminModerationReportSecurityTests.cs` y unitarias verdes 2026-12-02. | DONE |
| DEV-API041-04 · QA_TECNICA escenarios y fallos | API-041, ADMR-01..05; `tests/UtttGo.UnitTests/AdminModerationAndReportTests.cs`, `tests/UtttGo.IntegrationTests/AdminModerationReportEndpointTests.cs`, `tests/UtttGo.SecurityTests/AdminModerationReportSecurityTests.cs` | Unitarias, integración y seguridad cubren Admin-only, CAS, validación, rate limit y dependencia caída. **Hecho**: suites Release 437/324/198 y OpenAPI 2026-12-02. | DONE |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md), tareas y [guía](../../../docs/sdd-guia-api-atomica.md); comprobar Git, elegir solo tarea cuyas dependencias y autorización estén cumplidas; no inferir aprobación por código o dobles.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API041-01 | DOCUMENTAL | DONE | NO | Estados, DTO, CAS, auditoría y códigos ratificados | - | 2026-12-02 [spec](spec.md) resultado validado |
| DEV-API041-02 | IMPLEMENTACION | DONE | SI | Contrato Reviews y endpoint Admin implementados | DEV-API041-01 | 2026-12-02 [pruebas](../../../tests/UtttGo.IntegrationTests/AdminModerationReportEndpointTests.cs) resultado verde |
| DEV-API041-03 | IMPLEMENTACION | DONE | SI | Auditoría actor/UTC y rate limit fail-closed | DEV-API041-02 | 2026-12-02 [seguridad](../../../tests/UtttGo.SecurityTests/AdminModerationReportSecurityTests.cs) resultado verde |
| DEV-API041-04 | QA_TECNICA | DONE | SI | Escenarios funcionales, seguridad y OpenAPI | DEV-API041-02/03 | 2026-12-02 [evidencia](../../../docs/evaluation/test-results.md) resultado verde |
