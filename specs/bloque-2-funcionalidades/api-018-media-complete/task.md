# API-018 — Completar subida y moderar imagen · task

Estado de aprobación de la ficha: PENDIENTE

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. La implementación local candidata existe; no exponer asset hasta moderación ni crear código de Catalog aquí.

## Tareas ejecutables sin cambiar contrato

No hay tareas técnicas READY para aceptación externa: la ficha funcional existe, pero IAM, proveedor real y despliegue siguen siendo gates.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API018-01 · DOCUMENTAL aprobar transición | BR-007, CMP-01/02/03/04; solo `spec.md`, `plan.md`, `task.md` tras acta | Acta funcional y ficha conciliada; seguridad/IAM y política productiva permanecen separadas. | DONE_FUNCTIONAL / BLOCKED_EXTERNAL |
| DEV-API018-02 · IMPLEMENTACION validar asset y objeto | BR-007, CMP-01/04; `Modules/Media/` | Propiedad, PendingUpload y HEAD S3 implementados y probados localmente; no acredita AWS real. | DONE_LOCAL |
| DEV-API018-03 · IMPLEMENTACION moderar y transicionar | BR-007, CMP-01/02/03; `src/UTTTGO.Api/Modules/Media/` | Rekognition, CAS, borrado y estados fail-closed probados con doble; aceptación del proveedor real pendiente. | DONE_LOCAL / BLOCKED_EXTERNAL |
| DEV-API018-04 · QA_TECNICA carreras/fallo cerrado | BR-007, CMP-02/03/04; suites Media | Carreras, propiedad, estados y fallos locales cubiertos; LocalStack no acredita privacidad ni SigV4 AWS. | DONE_LOCAL / BLOCKED_EXTERNAL |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md); verificar API-017 y acta fase 05, usar solo dobles/emulador no productivo.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API018-01 | DOCUMENTAL | DONE_FUNCTIONAL | NO | Acta funcional y ficha conciliada | - | Ficha 2026-12-02 |
| DEV-API018-02 | IMPLEMENTACION | DONE_LOCAL | SI | Código y pruebas locales | DEV-API018-01 | Suites locales; sin AWS |
| DEV-API018-03 | IMPLEMENTACION | DONE_LOCAL | SI | Doble Rekognition y CAS | DEV-API018-01, DEV-API018-02 | Suites locales; sin proveedor real |
| DEV-API018-04 | QA_TECNICA | DONE_LOCAL | SI | Mongo/Redis/Testcontainers y LocalStack | DEV-API018-02, DEV-API018-03 | E2E local; sin privacidad AWS |
