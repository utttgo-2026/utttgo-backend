# API-036 - Tareas

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

La task ejecuta la spec y el plan aprobados. Solo modifica notificaciones
propias y no envía FCM.

## Tareas ejecutables sin cambiar contrato

Las cuatro tareas de esta ficha son el alcance aprobado y se cerraron el
2026-12-02.

## Tareas bloqueadas hasta decisión y gates SDD

No quedan tareas bloqueadas dentro del contrato aprobado. La emisión y
retención de entradas queda fuera de esta task.

| ID - objetivo | Requisito; archivos | Acción y evidencia | Estado |
|---|---|---|---|
| DEV-API036-01 · Ratificar contrato | API-036, NOTR-01..04; fichas SDD | **Hecho**: 404 uniforme e idempotencia ratificados 2026-12-02 | DONE |
| DEV-API036-02 · Implementar PATCH | API-036; controller/servicio/validator | **Hecho**: update propio atómico implementado 2026-12-02 | DONE |
| DEV-API036-03 · Reutilizar persistencia | API-036; repositorio/índice API-035 | **Hecho**: colección e índice compartidos 2026-12-02 | DONE |
| DEV-API036-04 · QA y OpenAPI | API-036; tres suites y snapshot | **Hecho**: resultado local documentado en [memoria](../../../memoria.md) 2026-12-02 | DONE |

## Guía de ejecución con OpenCode

Leer constitución, spec, plan y esta task. Ejecutar sin FCM real ni producción.

## Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API036-01 | DOCUMENTAL | DONE | NO | Aprobada: [spec](spec.md) | - | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API036-02 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API036-01 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API036-03 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API036-02 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API036-04 | QA_TECNICA | DONE | SI | Aprobada: [spec](spec.md) | DEV-API036-02/DEV-API036-03 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
