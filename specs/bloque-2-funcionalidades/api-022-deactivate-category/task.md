# API-022 — Desactivar categoría · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. No equivale a DELETE de productos ni a cancelar pedidos.

## Tareas ejecutables sin cambiar contrato

DEV-API022-01..04 están READY con borrado físico condicionado y `409` documentados en `spec.md`.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API022-01 · DOCUMENTAL ratificar DELETE | RF-09/12, CATD-01/02/03/04 | ID, HTTP, repetición, asociación y caché aprobados en `spec.md`; evidencia de validación SDD. | READY |
| DEV-API022-02 · IMPLEMENTACION acción Admin | RF-12, CATD-01/03; controller, service, repositorio y DI | Validar JWT Admin local y responder sin borrar productos; evidencia en código y build. | READY |
| DEV-API022-03 · IMPLEMENTACION borrado condicionado e invalidación | RF-09/12, CATD-01/02/04; repositorio y caché | Comprobar productos asociados, devolver `409` o borrar categoría, invalidar caché y no escribir products/Orders; evidencia en código. | READY |
| DEV-API022-04 · QA_TECNICA autorización/fallos | RF-09, CATD-02/03/04; pruebas y suites | Cubrir asociación, categoría ausente, token revocado, Buyer y fallos; evidencia final pendiente. | READY |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md). Verificar acta y modelo API-020; no resolver por cuenta propia política Orders.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API022-01 | DOCUMENTAL | READY | NO | Aprobada: [spec](spec.md) | - | Validación SDD |
| DEV-API022-02 | IMPLEMENTACION | READY | SI | Aprobada: [spec](spec.md) | DEV-API022-01 | Código y build |
| DEV-API022-03 | IMPLEMENTACION | READY | SI | Aprobada: [spec](spec.md) | DEV-API022-01, DEV-API022-02 | Código y build |
| DEV-API022-04 | QA_TECNICA | READY | SI | Aprobada: [spec](spec.md) | DEV-API022-02, DEV-API022-03 | Suites pendientes |
