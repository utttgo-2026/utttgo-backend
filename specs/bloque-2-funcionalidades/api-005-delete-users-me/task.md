# API-005 — Eliminar cuenta propia · task

Estado de aprobación de la ficha: APROBADA por el propietario, 2026-11-22 (alcance funcional DEC-003; gates técnicos abiertos).

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) →
[plan](plan.md) → tareas. La aprobación funcional de DEC-003 no equivale a
evidencia de ejecución fechada de cada tarea técnica. Identity no borra datos
de otro módulo.

## Registro histórico y conciliación de estados

Se conservan los estados **históricos** de la tabla anterior: DEV-API005-01,
02, 03, 05, 06, 08, 09 y 10 figuraban `DONE`; DEV-API005-04 y 07,
`IN_PROGRESS`. Ninguna de estas etiquetas prueba por sí sola el cierre
individual fechado. El control de ejecución siguiente usa `BLOCKED` para
la **verificación/cierre documental** de las nueve tareas aún sin artefacto
fechado individual; no afirma que el código de las ocho tareas históricamente
`DONE` haya desaparecido ni revoca la aprobación funcional. La tarea 01
conserva `DONE` por el acta funcional fechada y su [spec](spec.md).
No convertir 04/07 en `DONE` sin resultados de Docker/LocalStack fechados.

El alcance original era: 01 política DEC-003; 02 DELETE, CAS y revocación;
03 contratos y outbox; 04 QA de repetición, pedidos y purga; 05 operación
recuperable y consulta; 06 reautenticación; 07 fallos controlados; 08 fence
Orders/Identity; 09 worker post-TTL; 10 estado de Media. La tarea 06 decía
solo `auth_time`: [spec](spec.md) distingue el fallback implementado `iat`
con marca explícita de login del contrato anterior.

## Tareas ejecutables sin cambiar contrato

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción y criterio verificable | Estado |
|---|---|---|---|
| DEV-API005-01 · DOCUMENTAL política de baja | DEC-003, DEL-01/02; `spec.md`, `plan.md`, `task.md` | **Hecho**: conservar la ratificación funcional del 2026-11-22, su alcance y el historial; artefacto: [spec](spec.md), apartado «Política aprobada DEC-003». | DONE |

## Tareas bloqueadas hasta decisión y gates SDD

El bloqueo siguiente se refiere a **acreditar el cierre de cada tarea**, no a
una autorización para editar producción. La presencia de archivos/pruebas
indica alcance candidato, no resultado de suites del SHA actual.

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior y criterio verificable | Estado |
|---|---|---|---|
| DEV-API005-02 · IMPLEMENTACION DELETE y CAS | DEL-01/02; `AccountDeletionController.cs`, `DeleteOwnAccountService.cs`, `MongoUserRepositories.cs` (lectura) | Tras DEV-API005-01, recopilar evidencia fechada por tarea del DELETE, CAS, revocación y respuesta; inspeccionar [unitarias](../../../tests/UtttGo.UnitTests/DeleteOwnAccountServiceTests.cs) y ejecución local documentada. | BLOCKED |
| DEV-API005-03 · INTEGRACION contratos y purga | DEL-01/03; `IAccountDeletionMedia`, `MediaDeletionOutbox.cs` (lectura) | Tras DEV-API005-02, documentar resultado fechado de integración y purga idempotente con LocalStack sin AWS real; evidencia pendiente: [E2E](../../../tests/UtttGo.IntegrationTests/EndToEnd/AccountDeletionJourneyTests.cs). | BLOCKED |
| DEV-API005-04 · QA_TECNICA pedidos, repetición y seguridad | DEL-01..07; `DeleteOwnAccountEndpointTests.cs`, `DeleteOwnAccountSecurityTests.cs` (lectura) | Tras DEV-API005-02/03, ejecutar suites con Docker y guardar evidencia fechada de escenarios y fallos, no atribuir verde por mera presencia de pruebas. | BLOCKED |
| DEV-API005-05 · IMPLEMENTACION operación recuperable | DEL-03/05; `AccountDeletionOperationContracts.cs`, `MongoAccountDeletionOperationStore.cs` (lectura) | Tras DEV-API005-02, aportar evidencia individual fechada de recuperación por prueba opaca y worker; inspeccionar [E2E](../../../tests/UtttGo.IntegrationTests/EndToEnd/AccountDeletionJourneyTests.cs). | BLOCKED |
| DEV-API005-06 · SEGURIDAD reautenticación | DEL-04; `DeleteOwnAccountService.cs`, `LoginService.cs` (lectura) | Tras DEV-API005-02, cotejar fallback `iat` con marca de login explícito y obtener evidencia de seguridad individual fechada; decisión de ratificar diferencia `auth_time` pendiente de Identity. | BLOCKED |
| DEV-API005-07 · QA_TECNICA fallos parciales | DEL-03/05; `AccountDeletionJourneyTests.cs` (lectura) | Tras DEV-API005-03/04, ejecutar en Docker/LocalStack y guardar evidencia fechada de fallos S3, Redis, Mongo y recuperación, sin bucket productivo. | BLOCKED |
| DEV-API005-08 · CONCURRENCIA fence de Orders | DEL-07; `RedisAccountDeletionFence.cs`, `CreateOrderService.cs` (lectura) | Tras DEV-API005-02, aportar evidencia fechada de carrera y ausencia de pedido posterior a baja con contenedores aislados. | BLOCKED |
| DEV-API005-09 · RECUPERACION post-TTL | DEL-03; `DeleteOwnAccountService.cs` (lectura) | Tras DEV-API005-05, registrar evidencia fechada de worker tras expiración, sin persistir JWT; revisar [unitarias](../../../tests/UtttGo.UnitTests/DeleteOwnAccountServiceTests.cs). | BLOCKED |
| DEV-API005-10 · OBSERVABILIDAD purga Media | DEL-03; `AccountDeletionController.cs`, `IMediaDeletionStatusReader` (lectura) | Tras DEV-API005-03/05, registrar evidencia fechada de `mediaPurgeStatus` en GET sin PII ni claves S3; inspeccionar [endpoint](../../../tests/UtttGo.IntegrationTests/DeleteOwnAccountEndpointTests.cs). | BLOCKED |

## Guía de ejecución con OpenCode

No editar código ni ejecutar contra producción por esta conciliación.
Para cerrar un gate, registrar por ID comando, fecha, resultado y artefacto
enlace verificable; confirmar antes las decisiones de Identity, Orders,
Catalog y Media. No modificar estados de aprobación de la ficha sin acta
del equipo.

## Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia |
|---|---|---|---|---|---|---|
| DEV-API005-01 | DOCUMENTAL | DONE | NO | DEC-003 funcional, 2026-11-22 | - | 2026-11-22; [spec](spec.md): artefacto de política DEC-003 ratificada; no acredita ejecución externa. |
| DEV-API005-02 | IMPLEMENTACION | BLOCKED | SI | Gate: resultado individual fechado de DELETE/CAS/Redis | DEV-API005-01 | Código y pruebas presentes; cierre individual pendiente. |
| DEV-API005-03 | INTEGRACION | BLOCKED | SI | Gate: evidencia fechada de contratos/outbox y purga aislada | DEV-API005-02 | Código presente; resultado individual pendiente. |
| DEV-API005-04 | QA_TECNICA | BLOCKED | SI | Gate: Docker y resultados fechados de suites | DEV-API005-02, DEV-API005-03 | Históricamente IN_PROGRESS; cierre pendiente. |
| DEV-API005-05 | IMPLEMENTACION | BLOCKED | SI | Gate: resultado fechado de operación/worker | DEV-API005-02 | Código presente; resultado individual pendiente. |
| DEV-API005-06 | SEGURIDAD | BLOCKED | SI | Gate: Identity ratifica fallback y prueba fechada | DEV-API005-02 | Históricamente DONE; conciliación pendiente. |
| DEV-API005-07 | QA_TECNICA | BLOCKED | SI | Gate: pruebas fechadas de fallos con Docker/LocalStack | DEV-API005-03, DEV-API005-04 | Históricamente IN_PROGRESS; cierre pendiente. |
| DEV-API005-08 | CONCURRENCIA | BLOCKED | SI | Gate: prueba de carrera fechada y aislada | DEV-API005-02 | Código presente; resultado individual pendiente. |
| DEV-API005-09 | RECUPERACION | BLOCKED | SI | Gate: resultado post-TTL fechado | DEV-API005-05 | Código presente; resultado individual pendiente. |
| DEV-API005-10 | OBSERVABILIDAD | BLOCKED | SI | Gate: resultado fechado de GET de estado Media | DEV-API005-03, DEV-API005-05 | Código presente; resultado individual pendiente. |

## Restricciones

No usar Supabase `service_role` ni Admin API. No persistir access tokens ni
prueba completa de operación. No introducir acceso cross-module ni eliminar
pedidos, reseñas o chat desde Identity. No ejecutar contra producción.

## Evidencia requerida

Build Release, formato y las tres suites se deben ejecutar con Docker cuando
corresponda y dejar resultados fechados por tarea. La purga S3 requiere
prueba dedicada con doble o emulador local, nunca el bucket real.
`EndToEndHost` permanece como host HTTP interno; un servidor Kestrel
para Android requiere una tarea posterior.
