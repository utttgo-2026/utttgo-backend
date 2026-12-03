# API-021 — Editar o reactivar categoría · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. Modelo Catalog compartido API-020; no mutar productos ajenos.

## Tareas ejecutables sin cambiar contrato

DEV-API021-01..04 están READY con el contrato aprobado en `spec.md`; falta cerrar evidencia final de suites.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API021-01 · DOCUMENTAL ratificar PATCH | RF-12, EDT-01/02/03/04 | Campos, omisiones, reactivación, unicidad e HTTP aprobados en `spec.md`; evidencia de validación SDD. | READY |
| DEV-API021-02 · IMPLEMENTACION PATCH Admin | RF-12, EDT-01/03; controller, contracts, validators, service y DI | Validar rol local Admin/whitelist y modificar únicamente categoría; evidencia en código y build. | READY |
| DEV-API021-03 · IMPLEMENTACION reactivación e invalidación | RF-12, EDT-02/04; service, repositorio, caché y DI | Reactivar estado permitido e invalidar caché; no editar productos; evidencia en código. | READY |
| DEV-API021-04 · QA_TECNICA autorización/fallos | RF-12, EDT-01/03/04; pruebas y suites | Cubrir autorización, inexistencia, duplicados, rate limit y fallos; evidencia final pendiente. | READY |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md); confirmar acta y repositorio compartido API-020. No usar usuario Admin como identidad de vendedor.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API021-01 | DOCUMENTAL | READY | NO | Aprobada: [spec](spec.md) | - | Validación SDD |
| DEV-API021-02 | IMPLEMENTACION | READY | SI | Aprobada: [spec](spec.md) | DEV-API021-01 | Código y build |
| DEV-API021-03 | IMPLEMENTACION | READY | SI | Aprobada: [spec](spec.md) | DEV-API021-01, DEV-API021-02 | Código y build |
| DEV-API021-04 | QA_TECNICA | READY | SI | Aprobada: [spec](spec.md) | DEV-API021-02, DEV-API021-03 | Suites pendientes |
