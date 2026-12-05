# Conciliación acotada SDD e inventario — eval/hardening-dic4

Fecha: 2026-12-04. Base: `origin/eval/hardening-dic4` en
`1c0a08438e99d3e174088aad6d874f48b2223773` (idéntica al corte auditado).
Esta revisión no aprueba fichas, no modifica contratos ni altera código.

## Comando y resultado

Comando oficial: `python scripts/validate-sdd-atomic.py`, documentado en
`docs/sdd-guia-api-atomica.md` § «Una sola pasada» y en el propio script.
La excepción `LEGACY_FOLDERS` del script solo cubre API-001/002; no cubre
API-005 ni una propuesta sin aprobar. **No se cambió el validador.**

| Corte | Fichas examinadas | Errores | Errores nuevos |
|---|---:|---:|---:|
| Antes de editar | 44 | 169 | — |
| Después de esta conciliación | 44 | 138 | 0 respecto del corte inicial, comparando ficha y regla sin números de línea |

El comando aún devuelve código 1: **no declarar validación SDD verde**.

## Causas por regla, archivo y estado restante

| Ficha | Antes → después | Causa principal que permanece; archivo/regla | Bloqueo |
|---|---:|---|---|
| `api-005-delete-users-me` | 44 → 44 | `spec.md`, `plan.md`, `task.md`: 15+9+4 secciones canónicas ausentes, estados/escenarios y tabla de control de diez DEV con columnas incompatibles. | Migración semántica de trío histórico y conciliación de aprobación/evidencias por responsable Identity; no rellenar encabezados vacíos. |
| `product-delete-proposal` | 37 → 37 | Trío de propuesta sin secciones canónicas, estados, escenarios ni control DEV. | **Propuesta bloqueada**, sin autorización para declarar contrato, rutas ni tareas DONE; decisión del equipo antes de atomizar. |
| `api-003-logout` | 15 → 14 | `task.md`: filas detalladas 01–03 llevan un espacio antes de `\|` y además declaran DONE/IN_PROGRESS/PENDING frente a control BLOCKED; se encadenan falsas referencias/dependencias no reconocidas. | No ocultar la divergencia reformateando solo las filas: Identity/equipo debe conciliar estados/gates y pruebas con código ya presente. |
| `api-040-update-user-status` | 14 → 13 | `spec.md`: estructura canónica ausente y aprobación en negritas no reconocida; `plan.md`/`task.md` dicen PENDIENTE mientras `spec.md` dice APROBADA. | Aprobación explícita del spec consta en `memoria.md`, pero plan/task siguen describiendo código no existente. Reconciliación sustantiva con Admin/equipo antes de uniformar estados; no declarar aprobación integral. |
| `api-018-media-complete` | 9 → 8 | `task.md`: estados `DONE_FUNCTIONAL`/`DONE_LOCAL` no forman parte de READY/BLOCKED/DONE/NOT_APPLICABLE; 4 tareas detalladas sin criterio etiquetado. | Distinguir cierre funcional/local de gates AWS y probar evidencia individual antes de reclasificar DONE. |
| `api-030-create-review` | 9 → 4 | `task.md`: cuatro filas DONE sin fecha, enlace y resultado **por tarea**. | Dueño Reviews aporta evidencia fechada de cierre; no convertir suites agregadas en prueba individual inventada. |
| `api-031-list-seller-reviews` | 10 → 4 | `task.md`: cuatro DONE sin evidencia individual fechada. El `plan.md` decía PENDIENTE contra spec/task APROBADA por autorización explícita de 2026-11-23; se corrigió solo esa contradicción documentada. | Dueño Reviews aporta evidencia individual. |
| `api-037-order-messages-list` | 10 → 4 | `task.md`: cuatro DONE sin prueba individual fechada. | Chat documenta artefacto por DEV; distinguir suites previas y evidencia actual. |
| `api-038-send-order-message` | 10 → 4 | `task.md`: cuatro DONE sin prueba individual fechada. | Chat documenta artefacto por DEV; FCM/SignalR y limpieza compartida siguen sus decisiones propias. |
| `media-confirm` | 5 → 3 | `spec.md`: tabla con IDs `MED-CONF-*` y encabezado «Escenarios» no coinciden con patrón de escenarios atómicos del script; `task.md`: IDs `DEV-MEDIA-CONF-*` y controles no forman pareja detallada. | Mantener IDs y ruta comunicados; equipo SDD decide forma de fichas adicionales sin rebautizar escenarios/tareas para satisfacer un regex. |
| `media-get-asset` | 5 → 3 | Mismo desajuste de IDs `MED-GET-*` y `DEV-MEDIA-GET-*` en spec/task. | Mantener pendiente la aprobación integral; no renumerar IDs sin trazabilidad. |
| `api-017-media-upload-url` | 1 → 0 | `spec.md`: estado operativo local no reconocido, ahora etiqueta `IMPLEMENTED_PENDING_VERIFICATION`; aprobación PENDIENTE sin cambio. | Falta evidencia externa, no `VERIFIED`. |

## Continuación acotada API-005 (2026-12-04)

Sin tocar las demás fichas, la conciliación de `api-005-delete-users-me`
reduce sus errores de **44 → 0** y el total de **138 → 94** (44 fichas).
La validación global todavía sale con código 1: los **94** restantes son de
otras fichas y no se consideran resueltos. La tabla anterior documenta el
corte previo; esta sección registra el posterior, sin sobrescribir el
historial de 169 → 138.

Se alinearon `spec.md`, `plan.md` y `task.md` con
`AccountDeletionController`, `DeleteOwnAccountService`, `LoginService`,
almacén de operaciones, worker, contratos Media y pruebas existentes.
El DELETE requiere headers de operación y prueba; `auth_time` puede suplirse
con `iat` reciente solo si existe marca server-side de login explícito;
`GET /api/v1/users/me/deletion/{operationId}` devuelve `mediaPurgeStatus`.
La política DEC-003 de 2026-11-22 no se amplía. Se conservaron en `task.md`
los estados históricos `DONE`/`IN_PROGRESS`; solo la tarea documental
DEV-API005-01 conserva `DONE` en el control canónico con artefacto y fecha.
Los demás controles quedan `BLOCKED` **para acreditar su cierre**, sin
desmentir la presencia del código ni declarar ejecuciones nuevas.

Pendiente de decisión del equipo: ratificar el fallback `iat` frente al
contrato anterior basado solo en `auth_time`; resolver los datos compartidos
y el destino definitivo de productos `Paused` bajo BR-011/DEC-003; decidir
conciliación de fallos best-effort de device tokens y Supabase. Pendiente
de evidencia fechada por tarea: Docker/LocalStack, dispatcher S3 y pruebas
externas controladas. No se tocó el validador ni el contrato HTTP real.

## Continuación acotada: API-003, API-040 y tareas con evidencia pendiente (2026-12-04)

Comando: `python scripts/validate-sdd-atomic.py`. Antes: **94** errores
en 44 fichas; después: **67** en 44 fichas (salida 1, no verde).
`git diff --check` comprueba únicamente whitespace. La tabla de causas de
la primera conciliación arriba es histórica, no el estado final.

| Ficha y archivo con error | Antes → después | Conciliación y fuente | Gate pendiente |
|---|---:|---|---|
| API-003 `task.md` (8), `spec.md` (3), `plan.md` (3) | 14 → 0 | Filas con espacio inicial ya se reconocen; estados históricos IN_PROGRESS/PENDING quedan en texto y control BLOCKED de cierre. DEV-API003-01 DONE conserva fecha 2026-11-21 y [memoria](../../memoria.md) como artefacto. `AuthController`, `LogoutService`, `JwtRevocationIdentifier` y tests Logout muestran implementación presente, no verificación nueva. | Identity/Seguridad deben decidir `jti` obligatorio ratificado frente al identificador real `session_id`/`jti`/SHA-256; equipo móvil y proveedor deben conciliar integración y resultados fechados, sin declarar refresh aprobado. |
| API-040 `spec.md` (13) | 13 → 0 | Secciones canónicas con contenido trazable; aprobación explícita **ya registrada** en [memoria](../../memoria.md) 2026-11-25 se concilia con plan/task. `AdminUsersStatusController`, `AdminUserStatusService`, contratos y pruebas existentes desmienten que la ruta no exista. | Admin/Identity/Catalog/Notifications deben decidir recuperación ante fallo posterior a la escritura; código devuelve `503` pero no prueba ausencia de mutación parcial. Pruebas individuales fechadas y curl siguen pendientes. |
| API-031 `task.md` | 4 → 4 | Revisión de tareas DONE frente a código Reviews y [suites agregadas](test-results.md) de 2026-12-02; estas no acreditan cada DEV. Sin edición en este corte. | Dueño Reviews aporta comando/resultado/artefacto fechados para DEV-API031-01..04, o concilia el estado histórico sin fingir cierre. |
| API-037 `task.md` | 4 → 4 | `ChatServiceTests`, `ChatEndpointTests` y prueba del índice TTL existen; [suites agregadas](test-results.md) no acreditan cada DEV. Sin edición. | Chat aporta evidencia individual de DEV-API037-01..04; decisiones compartidas de privacidad siguen abiertas. |
| API-038 `task.md` | 4 → 4 | Mismas fuentes Chat; no se atribuye resultado agregado a cada DEV. Sin edición. | Chat aporta evidencia individual de DEV-API038-01..04; FCM/SignalR quedan en su propio alcance. |
| API-018 `task.md` | 8 → 8 | Estados `DONE_LOCAL`/`DONE_FUNCTIONAL` son históricos y no equivalen a `DONE` con prueba individual. | Equipo Media decide equivalencia y aporta resultado por tarea; gates AWS pendientes. |
| API-030 `task.md` | 4 → 4 | Cuatro DONE sin cierre individual fechado. | Dueño Reviews aporta evidencia verificable por DEV. |
| `media-confirm`, `media-get-asset` (spec/task) | 6 → 6 | IDs históricos de rutas adicionales no coinciden con patrón de validador. | Equipo SDD aprueba representación atómica sin perder trazabilidad. |
| `product-delete-proposal` (spec/plan/task) | 37 → 37 | Propuesta **bloqueada**, intacta. | Decisión de producto/equipo antes de declarar contrato o tareas. |

Por archivo y causa antes de esta continuación: API-003 plan 3 referencias
a DEV inexistentes, spec 3 referencias y task 8 (detalle no leído por espacio
inicial y dependencias); API-040 spec 12 encabezados ausentes y un estado de
aprobación con negritas; API-031/037/038 task 4 DONE sin evidencia fechada
cada una; API-030 task 4; API-018 task 4 criterios y 4 estados no canónicos;
Media adicional spec 2 + task 1 por ficha; propuesta producto spec 18,
plan 12, task 7. Ninguna aprobación o prueba nueva se infiere de la mera
presencia de código; el validador no se editó.

## Revisión previa a PR: conciliación puntual (2026-12-04)

Antes de esta pasada: **67** errores; después: **63** en 44 fichas. La
reducción de cuatro corresponde solo a los criterios verificables de
DEV-API018-01..04 en `api-018-media-complete/task.md`: se citaron el código
`MediaService.ConfirmAsync`, pruebas unitarias, de seguridad y E2E existentes
y los gates externos, **sin afirmar ejecución nueva**. Los cuatro estados
históricos `DONE_FUNCTIONAL`/`DONE_LOCAL` continúan sin reconocimiento del
validador y no se cambiaron. El total sigue rojo; el validador no se tocó.

Se precisó en API-040 que ADMS-08 conserva la garantía contractual de no dejar
mutación parcial, pero `AdminUserStatusService` puede escribir antes de fallar
en revocación, tokens, Catalog o auditoría; recuperación/consistencia requieren
decisión del equipo. API-003 conserva el `jti` históricamente exigido y
distingue `session_id`/`jti`/hash en código y el **intento**, no garantía,
de logout global mediante `SupabaseSessionRevoker`. API-005 sitúa ese intento
dentro del lease según `DeleteOwnAccountService`. En `EVIDENCE.md` se
separaron 169 errores originales de 63 actuales y aquí se restauró el prefijo
`/api/v1` de la ruta de consulta. No se cambió ningún contrato aprobado.

Pendientes de decisión: identificador de revocación de API-003 y alcance de
sesión Supabase/móvil; consistencia/recuperación de API-040; fallback `iat`,
datos compartidos y destino de productos `Paused` de API-005; equivalencia
de estados locales de API-018 y gates AWS. También siguen pendientes las
pruebas individuales fechadas de Reviews/Chat y la propuesta de borrado
de producto, que continúa bloqueada.

Correcciones verificables realizadas: etiquetas operativas según
`docs/sdd-guia-api-atomica.md` (sin elevar a VERIFIED), encabezados de preparación
de Chat ya respaldados por su texto, aprobación previa explícita de API-030/031,
etiquetas de criterios en tareas DONE preexistentes (sin agregar prueba nueva), y
normalización a PENDIENTE en plan/task de las dos fichas Media adicionales. La
aprobación *funcional comunicada* se conserva en el cuerpo: no equivale a
aprobación integral. El informe de errores agrupa causa raíz; los conteos son
errores del script, no número de decisiones faltantes.

## Inventario comprobado

`docs/openapi/media-catalog-pr33.json` tiene **42 `paths` distintos / 50 verbos
HTTP**; los 22 `*Controller.cs` tienen 50 atributos `[Http...]` en conjunto.
El snapshot incluye `GET /health` pero **no** las dos rutas operativas generadas
en `src/UTTTGO.Api/Program.cs`: `GET /openapi` (UI) y
`GET /openapi/v1.json` (documento generado). Contándolas aparte se obtienen
**44 rutas / 52 operaciones** del host; no son 44 fichas funcionales aprobadas.
Se corrigió `docs/evaluation/EVIDENCE.md` sin añadir/eliminar rutas ni tocar el
snapshot JSON.

Para reproducir el conteo del snapshot en PowerShell:

```powershell
$j = Get-Content docs/openapi/media-catalog-pr33.json -Raw | ConvertFrom-Json
$verbs = 'get','post','put','patch','delete','head','options'
$paths = @($j.paths.PSObject.Properties)
$count = 0
foreach ($p in $paths) {
    $count += @($p.Value.PSObject.Properties | Where-Object Name -In $verbs).Count
}
"$($paths.Count) rutas; $count operaciones"
```

La comparación antes/después de errores se realizó con salida del validador,
normalizando únicamente la ruta temporal y los números de línea; no se omitieron
reglas ni se modificó `scripts/validate-sdd-atomic.py`.
