# API-034 — Quitar producto favorito · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. Sin borrado físico de producto ni de favoritos ajenos.

## Tareas ejecutables sin cambiar contrato

Las tareas del alcance aprobado se completaron el 2026-12-02.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción, resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API034-01 · DOCUMENTAL ratificar DELETE | API-034, FAVR-01..04; `spec.md`, `plan.md`, `task.md` tras acta | Producto/Favorites/seguridad deciden ID/body, ausente/HTTP, retirado y carrera PUT-DELETE. **Hecho**: contrato ratificado 2026-12-02. | DONE |
| DEV-API034-02 · IMPLEMENTACION guard | API-034, FAVR-01/03/04; `Modules/Favorites/` y `src/UTTTGO.Api/Program.cs` | Resolver actor, validar ID, DELETE sin acceso Catalog, DI. **Hecho**: DELETE implementado 2026-12-02. | DONE |
| DEV-API034-03 · IMPLEMENTACION borrado filtrado | API-034, FAVR-01/02; repositorio Favorites | DeleteOne por userId+productId, replay idempotente, sin editar producto. **Hecho**: persistencia verificada 2026-12-02. | DONE |
| DEV-API034-04 · QA_TECNICA carreras y seguridad | API-034, FAVR-02..04; pruebas de Favorites | Repetición, IDOR, token ausente y snapshot OpenAPI. **Hecho**: suites verdes documentadas 2026-12-02. | DONE |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md), [guía](../../../docs/sdd-guia-api-atomica.md); comprobar código de API-033 y acta.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API034-01 | DOCUMENTAL | DONE | NO | Aprobada: [spec](spec.md) | - | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API034-02 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API034-01 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API034-03 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API034-02 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API034-04 | QA_TECNICA | DONE | SI | Aprobada: [spec](spec.md) | DEV-API034-02/03 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
