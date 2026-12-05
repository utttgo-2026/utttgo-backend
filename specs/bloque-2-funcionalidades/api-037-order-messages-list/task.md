# API-037 — Historial de mensajes del pedido · task

Estado de aprobación de la ficha: APROBADA explícitamente para API-037

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. Solo lectura del historial; el envío pertenece a [API-038](../api-038-send-order-message/spec.md) y la purga obedece a DEC-005. Los IDs DEV no renumeran TASK históricos.

## Tareas ejecutables sin cambiar contrato

La implementación REST y la retención TTL están READY para verificación CI; DEC-003 queda fuera de esta entrega.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción exacta; resultado esperado; prueba/comando y evidencia | Estado |
|---|---|---|---|
| DEV-API037-01 · DOCUMENTAL ratificar contrato de lectura | API-037, MSGL-01..03/05; `spec.md`, `plan.md`, `task.md` | **Hecho**: contrato ratificado en [spec](spec.md): paginación, DTO, `404` ante tercero y almacenamiento Mongo; purga posterior separada. | DONE |
| DEV-API037-02 · IMPLEMENTACION modelo y repositorio | API-037, MSGL-01/03/05; `Modules/Chat/Infrastructure/MongoOrderMessageRepository.cs`, `Modules/Chat/Application/ChatService.cs` | **Hecho**: almacén `orderMessages`, índices e idempotencia y contrato de Orders publicados; evidencia en `Modules/Chat/`. | DONE |
| DEV-API037-03 · IMPLEMENTACION endpoint protegido | API-037, MSGL-01/02/04; `Modules/Chat/Controllers/OrderMessagesController.cs`, `src/UTTTGO.Api/Program.cs` | **Hecho**: GET con participación verificada y respuesta paginada sin campos ajenos; evidencia en controlador de Chat. | DONE |
| DEV-API037-04 · QA_TECNICA escenarios y fallos | API-037, MSGL-01..05; suites Unit/Integration/Security, `ChatMongoIndexesIntegrationTests` | **Hecho**: build, format, suites y definición del índice TTL verificadas previamente con Docker activo; evidencia de corte local en [resultados](../../../docs/evaluation/test-results.md), no AWS. | DONE |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md), tareas y [guía](../../../docs/sdd-guia-api-atomica.md); comprobar Git, elegir solo tarea cuyas dependencias y autorización estén cumplidas; no inferir aprobación por código o dobles.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API037-01 | DOCUMENTAL | DONE | NO | Contrato ratificado | - | Esta ficha/plan/task |
| DEV-API037-02 | IMPLEMENTACION | DONE | SI | Contrato Orders publicado | DEV-API037-01 | Código y tests añadidos |
| DEV-API037-03 | IMPLEMENTACION | DONE | SI | Participación por Orders | DEV-API037-02 | Endpoint y DI añadidos |
| DEV-API037-04 | QA_TECNICA | DONE | SI | Docker activo | DEV-API037-02/03 | Suites, `ChatMongoIndexesIntegrationTests`, build y format verdes |
