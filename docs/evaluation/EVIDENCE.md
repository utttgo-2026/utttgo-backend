# Evidencia real de evaluación

## Alcance y corte

Fecha de recopilación: **2026-12-02 local / 2026-12-03 UTC**. Checkout final:
`ce322d4` (`feat(db): add startup index checks and seed support`).

La validación de build, pruebas y SDD se ejecutó con el árbol Git limpio antes
de regenerar este documento. `EVIDENCE.md` se añadió después, por lo que el
worktree vuelve a quedar pendiente únicamente de este commit documental. No se
inventan resultados de CI/CD ni de servicios externos que no se pudieron consultar.

## 1. Suites `dotnet test`

Comandos ejecutados exactamente en el checkout anterior, con `-c Release
--no-build --logger "console;verbosity=minimal"`:

| Suite | Resultado observado | Fecha | SHA observado | Estado |
|---|---:|---|---|---|
| Unitarias | 437/437, 0 errores, 0 omitidas | 2026-12-02 | `ce322d4` | Verificado local |
| Integración | 325/325, 0 errores, 0 omitidas | 2026-12-02 | `ce322d4` | Verificado local |
| Seguridad | 198/198, 0 errores, 0 omitidas | 2026-12-02 | `ce322d4` | Verificado local |

Limitaciones:

- Se usó `--no-build`; no se ejecutó un build Release nuevo en esta recopilación.
- Las pruebas locales no acreditan por sí mismas Supabase, Atlas, IAM, S3
  privado, Rekognition, FCM ni seguridad distribuida en producción.
- El build Release se ejecutó antes de las suites y terminó con 0 errores y 0
  advertencias.

## 2. Endpoints del OpenAPI

Fuente: `docs/openapi/media-catalog-pr33.json`, `openapi: 3.1.1`, servidor
declarado `https://3.129.142.54.nip.io`. La propiedad `paths` del archivo
contiene **42 rutas distintas y 50 operaciones HTTP**, incluida `GET /health`.
El código expone además `GET /openapi` (UI) y `GET /openapi/v1.json`
(`Program.cs`, `MapGet` y `MapOpenApi`): **44 rutas y 52 operaciones** si se
incluyen ambas rutas operativas. Esas dos no están dentro de `paths` del
snapshot; ninguna cifra corresponde a las 42 fichas funcionales del Excel.

`Sí` significa que existe una ficha o fuente SDD identificable en el checkout.
`No` significa que no se encontró una ficha funcional específica; no implica que
la ruta sea inválida. `/openapi`, `/openapi/v1.json` y `/health` son operacionales,
no fichas API del inventario funcional. La tabla incluye las 42 rutas del JSON
y, señaladas aparte, las dos rutas operativas no incluidas en ese JSON.

| Ruta OpenAPI | Métodos | Spec/fuente SDD | Estado de spec |
|---|---|---|---|
| `/health` | GET | `specs/cross-cutting/api-health-probe/spec.md` | Sí |
| `/api/v1/sellers/activation-requests` | POST | `api-009-seller-activation` | Sí |
| `/api/v1/sellers/me` | GET, PATCH | DEC-019.d; `api-010-update-seller-profile` para PATCH | Sí, fuente DEC/ficha |
| `/api/v1/sellers/{sellerId}` | GET | `api-008-seller-public-profile` | Sí |
| `/api/v1/admin/reviews/{reviewId}/moderation` | PATCH | `api-041-moderate-review` | Sí |
| `/api/v1/orders/{orderId}/review` | POST | `api-030-create-review` | Sí |
| `/api/v1/sellers/{sellerId}/reviews` | GET | `api-031-list-seller-reviews` | Sí |
| `/api/v1/orders` | POST | `api-023-create-order` | Sí |
| `/api/v1/orders/mine` | GET | `api-024-list-my-orders` | Sí |
| `/api/v1/orders/{orderId}` | GET | `api-025-order-detail` | Sí |
| `/api/v1/orders/{orderId}/cancel` | POST | `api-026-cancel-order` | Sí |
| `/api/v1/orders/{orderId}/status` | PATCH | `api-027-update-order-status` | Sí |
| `/api/v1/orders/{orderId}/delivery-token` | POST | `api-028-delivery-token` | Sí |
| `/api/v1/orders/{orderId}/delivery-confirmations` | POST | `api-029-confirm-delivery` | Sí |
| `/api/v1/sellers/me/orders` | GET | D-ORD-05; fuente de Orders (`specs/phase-04-orders-cash/spec.md` §5.10) | Sí; implementado y probado (`GetSellerOrdersTests`, `SellerOrdersSecurityTests`) |
| `/api/v1/notifications` | GET | `api-035-list-notifications` | Sí |
| `/api/v1/notifications/{notificationId}/read` | PATCH | `api-036-mark-notification-read` | Sí |
| `/api/v1/notifications/device-tokens` | POST | No se encontró ficha específica | No |
| `/api/v1/notifications/device-tokens/{deviceTokenId}` | DELETE | No se encontró ficha específica | No |
| `/api/v1/media/upload-url` | POST | `api-017-media-upload-url` | Sí |
| `/api/v1/media/{mediaAssetId}/complete` | POST | `api-018-media-complete` | Sí |
| `/api/v1/media/confirm` | POST | `media-confirm/spec.md` | Sí, ficha adicional |
| `/api/v1/media/{mediaAssetId}` | GET | `media-get-asset/spec.md` | Sí, ficha adicional |
| `/api/v1/users/me` | DELETE, GET, PATCH | `api-005-delete-users-me`, `api-006-users-me`, `api-007-update-users-me` | Sí |
| `/api/v1/users/me/deletion/{operationId}` | GET | `api-005-delete-users-me` | Sí, dentro del contrato API-005 |
| `/api/v1/auth/register` | POST | `api-001-register` | Sí |
| `/api/v1/auth/login` | POST | `api-002-login` | Sí |
| `/api/v1/auth/me` | GET | `api-004-auth-me` | Sí |
| `/api/v1/auth/logout` | POST | `api-003-logout` | Sí |
| `/api/v1/favorites` | GET | `api-032-list-favorites` | Sí |
| `/api/v1/favorites/{productId}` | PUT, DELETE | `api-033-add-favorite`, `api-034-remove-favorite` | Sí |
| `/api/v1/orders/{orderId}/messages` | GET, POST | `api-037-order-messages-list`, `api-038-send-order-message` | Sí; REST y purga TTL desplegados; SignalR/FCM fuera de alcance |
| `/api/v1/admin/categories` | POST | `api-020-create-category` | Sí |
| `/api/v1/admin/categories/{categoryId}` | PATCH, DELETE | `api-021-update-category`, `api-022-deactivate-category` | Sí |
| `/api/v1/categories` | GET | `api-019-list-categories` | Sí |
| `/api/v1/products` | GET, POST | `api-011-list-products`, `api-013-create-product` | Sí |
| `/api/v1/products/{productId}` | GET, PATCH | `api-012-product-detail`, `api-014-update-product` | Sí |
| `/api/v1/products/{productId}/availability` | PATCH | `api-015-product-availability` | Sí |
| `/api/v1/sellers/me/products` | GET | `seller-own-products` (ruta adicional, aprobada 2026-12-09) | Sí; ruta adicional fuera del inventario de 42 fichas |
| `/api/v1/admin/users` | GET | `api-039-list-users` | Sí |
| `/api/v1/admin/users/{userId}/status` | PATCH | `api-040-update-user-status` | Sí |
| `/api/v1/admin/reports/weekly` | GET | `api-042-weekly-reports` | Sí |

**Chat API-037/038:** REST y purga TTL (`createdAt_ttl_3d`, `expireAfterSeconds=259200`) implementados y desplegados; SignalR y FCM de mensajes quedan fuera del alcance aprobado y pendientes. **D-ORD-05:** `GET /api/v1/sellers/me/orders` implementado y probado (`GetSellerOrdersTests`, `SellerOrdersSecurityTests`).

Rutas operativas adicionales del host, **fuera de `paths` del snapshot**:

| Ruta operativa | Método | Fuente de verdad |
|---|---|---|
| `/openapi` | GET | `src/UTTTGO.Api/Program.cs` (`MapGet`) |
| `/openapi/v1.json` | GET | `src/UTTTGO.Api/Program.cs` (`MapOpenApi`) |

## 3. CI y CD

### CI

Fuente: `.github/workflows/ci-1.yml`. El workflow se activa en pull requests a
`main` y pushes a ramas `feature/**` y `main`.

| Job | Función | Bloqueante según workflow |
|---|---|---|
| `backend` | Restore/NuGetAudit, format, build, unitarias, integración, seguridad y secret scan | Sí; requerido por `quality-gate` |
| `sast` | Semgrep con hallazgos `ERROR` | Sí; requerido por `quality-gate` |
| `mutation` | Stryker con umbral 50 | Sí; requerido por `quality-gate` |
| `container` | Build, Dockle ERROR, Trivy HIGH/CRITICAL y SBOM | Sí; requerido por `quality-gate` |
| `dast` | ZAP baseline y API scan | Sí; requerido por `quality-gate` |
| `fuzz` | Schemathesis, falla ante respuestas 5xx | Sí; requerido por `quality-gate` |
| `quality-gate` | Falla si cualquiera de los seis jobs anteriores no termina `success` | Sí |

No se verificó en este corte un run remoto de GitHub Actions ni su estado final.
La existencia y las condiciones de los jobs se verificaron leyendo el workflow.

### CD

Fuente: `.github/workflows/cd-deploy.yml`.

| Job | Función | Estado verificable aquí |
|---|---|---|
| `gate` | Permite workflow manual o `workflow_run` de CI-1 exitoso sobre push a `main` | Workflow inspeccionado; ejecución remota no verificada |
| `build_image` | Construye/publica GHCR con SHA/SemVer, provenance, SBOM y firma Cosign | Workflow inspeccionado; publicación remota no verificada |
| `deploy` | OIDC AWS, SSM `AWS-RunShellScript`, pull de imagen y smoke | Workflow inspeccionado; ejecución CD actual no verificada |

El archivo declara CD por SSM y puerto 22 cerrado. No se debe presentar esto como
una prueba de un despliegue concreto sin run ID y salida del run.

## 4. HTTPS, headers y compresión

Dominio probado: `https://3.129.142.54.nip.io`.

### `curl -I /health`

Comando:

```text
curl.exe -k -I --max-time 30 https://3.129.142.54.nip.io/health
```

Resultado real: **405 Method Not Allowed**, porque el endpoint permite GET y la
opción `-I` envía HEAD. Headers observados:

```text
HTTP/1.1 405 Method Not Allowed
Server: nginx
Date: Thu, 03 Dec 2026 00:39:22 GMT
Connection: keep-alive
Allow: GET
X-Content-Type-Options: nosniff
X-Frame-Options: SAMEORIGIN
Referrer-Policy: strict-origin-when-cross-origin
```

Esto no prueba que `/health` esté sano; solo prueba la respuesta HTTPS a HEAD.

### GET HTTPS real y TLS observable

Comando:

```text
curl.exe -k -v --max-time 30 https://3.129.142.54.nip.io/health -o NUL
```

Resultado real: conexión establecida a `3.129.142.54:443`, ALPN HTTP/1.1,
respuesta `HTTP/1.1 200 OK`, `Server: nginx`, `Content-Type: application/json;
charset=utf-8`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`
y `Referrer-Policy: strict-origin-when-cross-origin`.

El cliente Windows Schannel no mostró en esta salida la versión TLS ni el
detalle del certificado. La validación criptográfica se ejecutó con `-k`, por lo
que **la validez de cadena/certificado TLS queda no verificada** en esta prueba.

### Content-Encoding

Comando:

```text
curl.exe -k -sS --max-time 30 -D - -o NUL \
  -H "Accept-Encoding: gzip" https://3.129.142.54.nip.io/openapi/v1.json
```

Resultado real:

```text
HTTP/1.1 200 OK
Content-Type: application/json;charset=utf-8
Content-Encoding: gzip
Vary: Accept-Encoding
X-Content-Type-Options: nosniff
X-Frame-Options: SAMEORIGIN
Referrer-Policy: strict-origin-when-cross-origin
```

La compresión gzip está verificada para el documento OpenAPI con esa cabecera.
No se probó Brotli en esta recopilación.

## 5. Deuda conocida del validador SDD

Comando ejecutado con el árbol limpio:

```text
python scripts/validate-sdd-atomic.py
```

Resultado del corte original (antes de la conciliación documental de esta
rama): **44 fichas; 169 errores**. No se corrigieron automáticamente
durante aquella preparación. El corte actual de esta rama es **44 fichas;
63 errores**, aún con salida no exitosa; ver
[`sdd-validation-dic4.md`](sdd-validation-dic4.md). Las fichas afectadas
observadas en el corte original incluyen:

- `api-003-logout`: estado operativo, referencias y dependencias DEV inconsistentes.
- `api-005-delete-users-me`: secciones obligatorias, estado y forma de tablas.
- `api-017-media-upload-url` y `api-018-media-complete`: estado operativo y
  tareas con estados/criterios que el validador no reconoce.
- `api-030-create-review` y `api-031-list-seller-reviews`: aprobación/estado y
  evidencia fechada de tareas.
- `api-037-order-messages-list` y `api-038-send-order-message`: preparación,
  estado operativo y evidencia de tareas.
- `api-040-update-user-status`: secciones obligatorias y estados.
- `media-confirm`, `media-get-asset` y `product-delete-proposal`: estructura
  atómica incompleta, escenarios/tablas y estados de aprobación.

El total también incluye errores de estructura y referencias cruzadas en otras
fichas del Bloque 2. Esta deuda es documental; no se presenta como validación
SDD verde.

## 6. Pendientes y cerrados

La tabla distingue evidencia del checkout, evidencia externa observada y tareas
pendientes. Un commit citado como referencia de implementación no equivale a una
prueba productiva.

| Tema | Estado | Evidencia/commit | Pendiente o límite |
|---|---|---|---|
| Build y suites unitarias, integración y seguridad | Cerrado localmente | SHA final `ce322d4`; build 0/0 y suites 437/325/198 | No sustituye CI remoto ni integraciones productivas |
| OpenAPI con Media, Favorites, Notifications y Admin | Cerrado en archivo local | SHA final `ce322d4`; `docs/openapi/media-catalog-pr33.json` | No prueba funcionamiento de cada operación en producción |
| Health HTTPS GET | Cerrado para esta sonda | Observación 2026-12-03 00:39:46 UTC | TLS certificado/cadena no verificados porque se usó `-k` |
| `curl -I /health` | Cerrado como comportamiento observado | 405 con `Allow: GET` | No usar HEAD como sonda de salud |
| Content-Encoding gzip | Cerrado para OpenAPI | Observación 2026-12-03 00:39:23 UTC | Brotli no verificado |
| CI workflow y quality gate | Cerrado documentalmente | `ci-1.yml` en SHA final `ce322d4` | Run remoto y estado final no verificados |
| CD OIDC/SSM/GHCR | Cerrado documentalmente | `cd-deploy.yml`; commits relacionados `2e24e29`, `ad9f83e` | Run CD actual, digest desplegado y smoke asociado no verificados |
| Media/S3/Rekognition real | Pendiente/parcial | Fichas Media y pruebas locales | IAM, privacidad S3, proveedor Rekognition y evidencia productiva no verificados |
| FCM productivo | Pendiente/parcial | Código y pruebas locales | Envío real y limpieza de tokens inválidos no verificados |
| MFA/step-up, SIEM, auditoría inmutable y KMS/HSM | Pendiente | `docs/evaluation/fintech-roadmap.md` | No implementado o no evidenciado en este checkout |
| DR/restore | Pendiente | `docs/operations/backup-dr.md` | No se ejecutó ningún restore en esta recopilación |
| DELETE de producto | Pendiente | `specs/bloque-2-funcionalidades/product-delete-proposal/` | Propuesta bloqueada; no hay ruta aprobada |

## Conclusión

La evidencia real disponible confirma suites locales verdes, un snapshot OpenAPI
local con 50 operaciones (52 contando las dos rutas operativas fuera del JSON),
HTTPS GET `/health` `200` y gzip para OpenAPI. No confirma un
run CI/CD remoto actual, TLS validado sin `-k`, ni integraciones externas
completas. El validador SDD sigue rojo: **169 errores en el corte original,
63 pendientes en esta rama**; ninguna cifra implica certificación.
No se declara certificación ni cumplimiento de seguridad por la sola presencia
de estos resultados.
