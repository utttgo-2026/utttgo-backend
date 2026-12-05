# API-005 - Eliminar cuenta propia - spec

Estado de aprobación de la ficha: APROBADA por el propietario, 2026-11-22 (alcance funcional DEC-003; gates técnicos y evidencia externa abiertos).
Estado operativo: IMPLEMENTED_PENDING_VERIFICATION

## Identificación y autoridad

`DELETE /api/v1/users/me` y su consulta de recuperación `GET /api/v1/users/me/deletion/{operationId}`, conforme a RF-11, BR-011, DEC-003 y [trazabilidad](../../../docs/traceability.md). La autoridad es [constitución](../../../docs/constitution.md) → esta ficha → [plan](plan.md) → [tareas](task.md).

## Estado de aprobación

La aprobación funcional DEC-003 del 2026-11-22 se conserva; no equivale a
verificación del flujo completo de purga S3 ni resuelve por sí sola la
consistencia de datos compartidos o los gates técnicos pendientes de
[constitución](../../../docs/constitution.md) § 16. El código presente es
candidato implementado, no evidencia de aprobación productiva.

## Responsabilidad única

Identity coordina la baja de la cuenta autenticada y solo modifica `users` y `accountDeletionOperations`. Orders se consulta mediante `IActiveOrderReader`; Catalog recibe la solicitud mediante `IAccountDeletionCatalog`; Media recibe una orden idempotente mediante `IAccountDeletionMedia` y es el unico modulo que elimina sus assets. Reviews, Chat y otros datos compartidos no se modifican desde esta ficha.

## Fuentes consultadas

- [Constitución](../../../docs/constitution.md) BR-011/DEC-003 y
  [memoria](../../../memoria.md) (decisión funcional del 2026-11-22).
- [AccountDeletionController](../../../src/UTTTGO.Api/Modules/Identity/Controllers/AccountDeletionController.cs),
  [DeleteOwnAccountService](../../../src/UTTTGO.Api/Modules/Identity/Application/DeleteOwnAccountService.cs),
  [contratos de operación](../../../src/UTTTGO.Api/Modules/Identity/Application/AccountDeletionOperationContracts.cs)
  y [almacén Mongo](../../../src/UTTTGO.Api/Modules/Identity/Infrastructure/MongoAccountDeletionOperationStore.cs).
- [Unitarias](../../../tests/UtttGo.UnitTests/DeleteOwnAccountServiceTests.cs),
  [endpoint con dobles](../../../tests/UtttGo.IntegrationTests/DeleteOwnAccountEndpointTests.cs),
  [seguridad](../../../tests/UtttGo.SecurityTests/DeleteOwnAccountSecurityTests.cs) y
  [flujo local con contenedores](../../../tests/UtttGo.IntegrationTests/EndToEnd/AccountDeletionJourneyTests.cs).

## Contrato aprobado

La política funcional ratificada se conserva a continuación. El contrato HTTP
ampliado se documenta separadamente según los controladores implementados;
la presencia de código y pruebas locales no cierra la aprobación externa.

## Politica aprobada DEC-003

1. La cuenta local pasa a `accountStatus=Deleted`.
2. Se anonimizan `displayName`, `email`, `phone` y `avatarMediaAssetId`; el correo es unico, no entregable y no reversible.
3. Se genera un `deletedUserRef` UUID aleatorio estable. Los datos compartidos conservan solo esa referencia cuando sus fichas dueñas lo soporten.
4. Los productos del vendedor se pausan mediante Catalog y no reciben nuevos pedidos.
5. Pedidos activos `Pending`, `Accepted`, `InPreparation` o `Ready` bloquean con `409`; estados terminales no bloquean.
6. Antes de cualquier mutacion destructiva se crea una operacion en `accountDeletionOperations` y se revoca la sesion actual en Redis con la politica de API-003: `revoked:{id}` hasta `exp`.
7. El logout global de Supabase es best-effort; no se usa `service_role` ni Admin API y su fallo no convierte una baja local completada en una respuesta falsa de error.
8. Tras la anonimización y pausa de publicaciones, Media registra un outbox idempotente por `ownerUserId` + `deletedUserRef`; un dispatcher elimina objetos staging/approved de S3 y marca los `mediaAssets` como `Deleted` con reintentos y lease.
9. Un worker de Identity retoma operaciones `Pending`, `RequiresIntervention` y `Processing` obsoletas (lease stale de un minuto) tras un fallo o reinicio. Nunca se persiste el access token ni se depende de su TTL para continuar.
10. Identity y Orders comparten un fence Redis por usuario/vendedor. DELETE conserva el fence hasta marcar la cuenta y pausar publicaciones; Orders vuelve a validar comprador y producto bajo el mismo fence antes de reservar stock y persistir.

## Contrato de entrada/salida

| Resultado | Contrato |
|---|---|
| `204` | Baja local y encolado de purga completados, sin body. La purga fisica de S3 continua asincronicamente. |
| `401 UNAUTHORIZED` | Bearer ausente, invalido, expirado, revocado, sujeto invalido o perfil ausente. |
| `409 ACTIVE_ORDER_CONFLICT` | Pedido activo; no se muta la cuenta. |
| `400 ACCOUNT_DELETION_HEADERS_REQUIRED` | Faltan `X-Account-Deletion-Id` (UUID) o `X-Account-Deletion-Proof` (secreto aleatorio de al menos 32 caracteres). |
| `503 ACCOUNT_DELETION_UNAVAILABLE` | Dependencia no disponible. Incluye `operationId`, `state` y `stage` cuando la operacion pudo persistirse. Reintento seguro con los mismos headers. |
| `200` en consulta | Estado sin PII: `operationId`, `status` (`Pending`, `Processing`, `Completed` o `RequiresIntervention`), `stage`, `failureCode` y `mediaPurgeStatus` (`status`, `attempts`, `nextAttemptAt`); el status Media puede ser `NotQueued`, `Pending`, `Processing`, `Failed` o `Completed`. |
| `404 ACCOUNT_DELETION_NOT_FOUND` | La pareja `operationId` + prueba no existe. |

DELETE no recibe body ni `userId`. Requiere los headers de idempotencia y prueba.
El sujeto proviene del JWT validado. La consulta de estado no usa JWT: exige
`X-Account-Deletion-Proof` junto al `operationId` de la ruta, valida el formato
de ambos y compara la prueba opaca almacenada solo como hash.

## Comportamiento implementado candidato

`DeleteOwnAccountService` exige un token de login con marca de reautenticación
explícita en Redis y `auth_time` reciente; si el proveedor omite `auth_time`,
acepta `iat` reciente (máximo 15 minutos) **solo con dicha marca**. La marca
se crea tras login con contraseña (`LoginService`); un refresh por sí solo no
la acredita. Adquiere el fence compartido, consulta pedidos activos, persiste
la operación, revoca el JWT antes de mutar, aplica el CAS en `users`, pausa
productos y encola la purga Media. La limpieza de `deviceTokens` se intenta
best-effort: su fallo no impide el `204` y requiere conciliación del dueño.
Un worker reanuda etapas persistidas tras un fallo; si el JWT expiró antes
de recuperar una operación en `Created`, avanza de etapa sin volver a
revocar el token expirado. El logout global Supabase también es best-effort.
`204` requiere haber encolado la purga; `status=Completed` indica baja local
terminada y purga encolada, mientras `mediaPurgeStatus.status=Completed`
informa de purga física registrada por Media. La acción real vive en
`AccountDeletionController`, no en `UsersController`.

## Funcionalidad requerida faltante

No se implementa eliminación de pedidos/reseñas/chat dentro de Identity.
Quedan pendientes el tratamiento de datos compartidos por sus módulos
dueños (BR-011, DEC-003), prueba no productiva de fallo y reintento real de
S3/Media, y evidencia externa Supabase/Redis/Atlas. El borrado definitivo
de productos exige una ficha Catalog aprobada; `Paused` no equivale a borrado.

## Seguridad y validaciones

- El cliente no decide identidad, estado, `deletedUserRef` ni productos.
- No se registran PII, tokens, `jti`, secretos ni respuestas completas de Supabase.
- Redis es fail-closed para la revocacion.
- Identity no accede a colecciones de otros modulos.
- Pedidos, reseñas y chat no se eliminan desde esta ficha; sus referencias futuras deben usar `deletedUserRef` mediante contratos dueños.
- Los pedidos compartidos se conservan temporalmente por su naturaleza transaccional; Orders debe anonimizar PII del participante usando `deletedUserRef` en su propia ficha, sin borrar la evidencia del pedido.
- Los productos no se borran: se pausan inmediatamente para impedir nuevas compras. Su eliminacion definitiva requiere una ficha de Catalog separada.
- Los assets de Media se eliminan de S3 mediante `mediaDeletionOutbox`; mientras exista un fallo de S3, el item queda pendiente/fallido para reintento.
- No se persiste ningun access token para reintentar Supabase. La revocacion local Redis es obligatoria; el logout global de Supabase se intenta con el token actual y queda explicitamente best-effort.
- La reautenticación reciente requiere marca server-side de login explícito y
  `auth_time` (o `iat` reciente si falta `auth_time`), ambos comprobados por el
  servicio; una confirmación visual en la app no es suficiente.
- La prueba de operacion nunca se devuelve completa, no se registra en logs y no permite consultar otra cuenta.
- Orders y Identity deben tomar el fence en orden canonico; una carrera gana el fence, y el perdedor revalida estado antes de crear pedido o mutar la cuenta.

## Escenarios Given/When/Then

| ID | Dado | Cuando | Entonces |
|---|---|---|---|
| DEL-01 | Sesion valida, sin pedidos activos y dependencias disponibles | DELETE | Anonimiza, pausa si aplica, persiste outbox de Media, revoca y responde `204`. |
| DEL-02 | Pedido activo como comprador o vendedor | DELETE | `409`, sin mutaciones. |
| DEL-03 | Operación `Pending`, `RequiresIntervention` o `Processing` stale tras fallo posterior | Worker | Continúa las etapas pendientes de forma idempotente, sin usar JWT expirado. |
| DEL-04 | JWT ausente, invalido, expirado o revocado | DELETE | `401`, sin mutaciones. |
| DEL-05 | Mongo, Orders, Catalog, Redis o Media falla; o falla el logout global Supabase | DELETE, worker o consulta | Dependencia crítica indisponible: `503` con operación persistida cuando aplica; fallo del logout global Supabase: la baja local puede responder `204` y el worker no depende del TTL JWT. |
| DEL-06 | Perfil local `Deleted` | Login posterior | Se rechaza la operacion. |
| DEL-07 | Pedido intenta entrar durante DELETE | DELETE y Orders concurrentes | El fence compartido fuerza `409`, `ACCOUNT_NOT_ACTIVE` o `PRODUCT_NOT_AVAILABLE`; no se reserva stock ni se crea pedido después de la baja. |

## Trazabilidad RF/RNF/AC/T-AUTH/TASK

| Fuente | Cobertura |
|---|---|
| RF-11, BR-011, AC-007, T-AUTH-10 | DEL-01..07 |
| API-003 | Revocacion Redis y sesion actual |
| Orders | `IActiveOrderReader` |
| Catalog | `IAccountDeletionCatalog` |
| Media | `IAccountDeletionMedia`, `mediaDeletionOutbox` y consulta de purga |
| Identity | DEV-API005-01..10, con estados actuales y registro histórico en [task](task.md) |

## Matriz de brechas

| Escenario | Estado local y límite de evidencia | Pendiente de cierre |
|---|---|---|
| DEL-01/02/05/07 | Código y pruebas locales existentes: unitarias, endpoint con dobles y E2E Testcontainers. | AWS real y consistencia compartida no acreditadas. |
| DEL-03/04/06 | Worker, recuperación post-TTL, rechazo de sesión y estado Media presentes en código/pruebas. | Evidencia externa y prueba individual fechada de gates pendientes. |

## Evidencia con nivel y fecha

- 2026-12-02: [resultados históricos de suites](../../../docs/evaluation/test-results.md),
  ejecutados en un corte anterior; no se atribuyen al SHA actual.
- [Evidencia de evaluación](../../../docs/evaluation/EVIDENCE.md) del
  corte anterior `ce322d4`: recopila resultados locales, pero no acredita
  resultados individuales de API-005 en este SHA ni IAM/Supabase/S3 reales.
- La inspección de controlador, servicio y tests en esta rama prueba presencia
  de implementación y casos candidatos, **no ejecución nueva** de E2E ni
  cumplimiento de todas las ramas en AWS.

## DRIFT y decisiones pendientes

- La ficha histórica daba por obligatorio `auth_time` sin fallback: el código
  admite `iat` reciente **con** marca explícita server-side de login.
- La ficha nombraba `UsersController` en el plan y `mediaPurge.status` en la
  respuesta; el código usa `AccountDeletionController` y `mediaPurgeStatus`.
- La limpieza de device tokens y logout global de Supabase son best-effort;
  confirmar con Identity/Notifications la conciliación de fallos persistentes.
- DEC-003 sigue funcionalmente ratificada, pero la constitución § 16 conserva
  decisiones técnicas de datos compartidos y reconciliación de publicaciones
  `Paused` frente a BR-011. No resolverlas desde esta ficha.

## Criterios de preparación para desarrollo

No se habilita nueva implementación por esta conciliación documental. Antes
de cerrar tareas pendientes: acta de decisiones de datos compartidos, pruebas
específicas con Docker/LocalStack autorizados, resultados fechados por tarea
y evidencia no productiva de integración externa. `IMPLEMENTED_PENDING_VERIFICATION`
no equivale a `VERIFIED`.

Las suites fechadas con Docker podrían acreditar el gate local, pero no la
integración externa. No se considera `VERIFIED` la purga hasta comprobar el
dispatcher con un emulador S3/doble controlado en entorno no productivo.
