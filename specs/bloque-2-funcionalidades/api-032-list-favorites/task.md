# API-032 — Listar favoritos propios · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. No implementar productos ni bajas de cuenta aquí.

## Tareas ejecutables sin cambiar contrato

Las tareas del alcance aprobado se completaron el 2026-12-02.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción, resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API032-01 · DOCUMENTAL ratificar listado | API-032, FAVL-01..04; `spec.md`, `plan.md`, `task.md` tras acta | Producto/Favorites/Catalog resuelven DTO, acceso, orden, pageSize, retirados y HTTP. **Hecho**: contrato ratificado 2026-12-02. | DONE |
| DEV-API032-02 · IMPLEMENTACION lector propio | API-032, FAVL-01/03; `Modules/Favorites/` y `src/UTTTGO.Api/Program.cs` | Filtrar userId server-side, paginar/ordenar en Mongo y registrar DI. **Hecho**: GET implementado y build Release verde 2026-12-02. | DONE |
| DEV-API032-03 · INTEGRACION estado Catalog | API-032, FAVL-02; `IProductSummaryReader` y Favorites | Proyección ligera de Catalog sin tocar `products` desde Favorites. **Hecho**: lector y servicio implementados 2026-12-02. | DONE |
| DEV-API032-04 · QA_TECNICA seguridad y baja | API-032, FAVL-01..04; pruebas de Favorites | Propiedad, token ausente, IDOR, Mongo Testcontainers y OpenAPI. **Hecho**: suites verdes documentadas 2026-12-02. | DONE |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md) y [guía](../../../docs/sdd-guia-api-atomica.md); comprobar actas/código antes de ejecutar tareas.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API032-01 | DOCUMENTAL | DONE | NO | Aprobada: [spec](spec.md) | - | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API032-02 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API032-01 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API032-03 | INTEGRACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API032-02 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API032-04 | QA_TECNICA | DONE | SI | Aprobada: [spec](spec.md) | DEV-API032-02/03 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
