# API-035 - Tareas

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

La task ejecuta la spec y el plan aprobados. No crea endpoints de escritura ni
envía FCM desde GET.

## Tareas ejecutables sin cambiar contrato

Las cuatro tareas de esta ficha son el alcance aprobado y se cerraron el
2026-12-02.

## Tareas bloqueadas hasta decisión y gates SDD

No quedan tareas bloqueadas dentro del contrato aprobado. La emisión de nuevas
entradas desde Orders/Chat queda fuera de esta task.

| ID - objetivo | Requisito; archivos | Acción y evidencia | Estado |
|---|---|---|---|
| DEV-API035-01 · Ratificar contrato | API-035, NOTL-01..04; fichas SDD | **Hecho**: contrato de DTO, paginación, unread e índice ratificado 2026-12-02 | DONE |
| DEV-API035-02 · Implementar lectura | API-035, controller/servicio/repositorio/validator/DI | **Hecho**: GET propio paginado implementado y probado 2026-12-02 | DONE |
| DEV-API035-03 · Persistencia e índice | API-035; `notifications` | **Hecho**: índice compuesto y PageSizeMax implementados 2026-12-02 | DONE |
| DEV-API035-04 · QA y OpenAPI | API-035; tres suites y snapshot | **Hecho**: resultado local documentado en [memoria](../../../memoria.md) 2026-12-02 | DONE |

## Guía de ejecución con OpenCode

Leer constitución, spec, plan y esta task. Ejecutar sin servicios FCM reales ni
entornos productivos.

## Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API035-01 | DOCUMENTAL | DONE | NO | Aprobada: [spec](spec.md) | - | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API035-02 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API035-01 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API035-03 | IMPLEMENTACION | DONE | SI | Aprobada: [spec](spec.md) | DEV-API035-02 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
| DEV-API035-04 | QA_TECNICA | DONE | SI | Aprobada: [spec](spec.md) | DEV-API035-02/DEV-API035-03 | 2026-12-02 resultado: [memoria](../../../memoria.md) |
