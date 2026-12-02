# API-033 — Marcar producto favorito · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. PUT por producto, no por oferta ni carrito.

## Tareas ejecutables sin cambiar contrato

Las tareas del alcance aprobado se completaron el 2026-12-02.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción, resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API033-01 · DOCUMENTAL ratificar PUT | API-033, FAVA-01..04; `spec.md`, `plan.md`, `task.md` tras acta | Producto/Favorites/Catalog definen elegibilidad, duplicados, body/HTTP. **Hecho**: contrato ratificado 2026-12-02. | DONE |
| DEV-API033-02 · IMPLEMENTACION guard y elegibilidad | API-033, FAVA-01/03/04; `Modules/Favorites/` y `src/UTTTGO.Api/Program.cs` | Validar JWT/userId, producto vía interfaz, no stock/cesta; registrar DI. **Hecho**: PUT implementado y build Release verde 2026-12-02. | DONE |
| DEV-API033-03 · IMPLEMENTACION escritura única | API-033, FAVA-01/02; repositorio e índice Favorites | Upsert e índice único por userId/productId. **Hecho**: persistencia idempotente verificada 2026-12-02. | DONE |
| DEV-API033-04 · QA_TECNICA carrera/fallos | API-033, FAVA-02..04; pruebas de Favorites | Carrera, IDOR, token ausente y snapshot OpenAPI. **Hecho**: suites verdes documentadas 2026-12-02. | DONE |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md), [guía](../../../docs/sdd-guia-api-atomica.md); verificar acta y código antes de programar.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API033-01 | DOCUMENTAL | DONE | NO | Aprobada: [spec](spec.md) | - | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API033-02 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API033-01 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API033-03 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API033-02 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API033-04 | QA_TECNICA | DONE | SI | Aprobada: [spec](spec.md) | DEV-API033-02/03 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
