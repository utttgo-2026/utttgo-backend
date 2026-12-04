# API-018 — Completar subida y moderar imagen · task

Estado de aprobación de la ficha: PENDIENTE

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. La implementación local candidata existe; no exponer asset hasta moderación ni crear código de Catalog aquí.

## Tareas ejecutables sin cambiar contrato

No hay tareas técnicas READY para aceptación externa: la ficha funcional existe, pero IAM, proveedor real y despliegue siguen siendo gates.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API018-01 · DOCUMENTAL aprobar transición | BR-007, CMP-01/02/03/04; solo `spec.md`, `plan.md`, `task.md` tras acta | Criterio verificable: cotejar [spec](spec.md) § Estado de aprobación con BR-007, aprobación funcional comunicada y gates IAM/seguridad aún abiertos; evidencia de ratificación integral pendiente, sin equiparar aprobación funcional a aprobación de ficha. | DONE_FUNCTIONAL / BLOCKED_EXTERNAL |
| DEV-API018-02 · IMPLEMENTACION validar asset y objeto | BR-007, CMP-01/04; `Modules/Media/` | Criterio verificable local: `MediaService.ConfirmAsync` exige propiedad, `PendingUpload` y HEAD; [unitarias](../../../tests/UtttGo.UnitTests/MediaServiceTests.cs) `MissingOrMismatchedObjectNeverStartsModeration` y [seguridad](../../../tests/UtttGo.SecurityTests/MediaCompleteSecurityTests.cs) `CompleteForAnotherOwnerReturns404WithoutStorageAccess` son pruebas existentes, no ejecución nueva ni evidencia AWS. | DONE_LOCAL |
| DEV-API018-03 · IMPLEMENTACION moderar y transicionar | BR-007, CMP-01/02/03; `src/UTTTGO.Api/Modules/Media/` | Criterio verificable local: inspeccionar `MediaService.ConfirmAsync` y [unitarias](../../../tests/UtttGo.UnitTests/MediaServiceTests.cs) `ConfirmationRequiresHeadAndIsIdempotent`/`UnconfiguredModeratorFailsClosedAndTerminalStateIsStable`; evidencia de proveedor Rekognition real y cierre de IAM pendientes. | DONE_LOCAL / BLOCKED_EXTERNAL |
| DEV-API018-04 · QA_TECNICA carreras/fallo cerrado | BR-007, CMP-02/03/04; suites Media | Criterio verificable local: [unitarias](../../../tests/UtttGo.UnitTests/MediaServiceTests.cs) `ConcurrentConfirmDoesNotRunSecondModerationOrChangeTerminalRejection` y [E2E](../../../tests/UtttGo.IntegrationTests/EndToEnd/MediaUploadCompleteIntegrationTests.cs) `AlteredSignedPutIsNotTrustedWithoutBackendHeadAndOwnership`; presencia de pruebas no acredita ejecución en este corte; evidencia de privacidad/SigV4 en AWS real pendiente. | DONE_LOCAL / BLOCKED_EXTERNAL |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md); verificar API-017 y acta fase 05, usar solo dobles/emulador no productivo.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API018-01 | DOCUMENTAL | DONE_FUNCTIONAL | NO | Acta funcional y ficha conciliada | - | Ficha 2026-12-02 |
| DEV-API018-02 | IMPLEMENTACION | DONE_LOCAL | SI | Código y pruebas locales | DEV-API018-01 | Suites locales; sin AWS |
| DEV-API018-03 | IMPLEMENTACION | DONE_LOCAL | SI | Doble Rekognition y CAS | DEV-API018-01, DEV-API018-02 | Suites locales; sin proveedor real |
| DEV-API018-04 | QA_TECNICA | DONE_LOCAL | SI | Mongo/Redis/Testcontainers y LocalStack | DEV-API018-02, DEV-API018-03 | E2E local; sin privacidad AWS |
