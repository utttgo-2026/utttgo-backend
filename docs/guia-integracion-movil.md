# Guía de integración móvil · UTTT-GO Backend

> Versión 1.9 · 2026-12-08 · Incluye generación asistida de descripciones con Bedrock y el flujo de imágenes de producto (Media + S3 + Rekognition). La guía distingue implementación local de verificación productiva.
> Fuente canónica: `docs/constitution.md` y `docs/traceability.md`; el documento OpenAPI vivo es `GET /openapi/v1.json` y la consola de lectura es `GET /openapi`.

## 1. Entorno y transporte

| Elemento | Valor |
|---|---|
| Base HTTPS (producción) | `https://3.129.142.54.nip.io` |
| Prefijo de la API | `/api/v1` |
| OpenAPI (JSON) | `https://3.129.142.54.nip.io/openapi/v1.json` |
| Swagger UI (solo lectura) | `https://3.129.142.54.nip.io/openapi` |
| Sonda operativa | `GET /health` → `200 {"status":"Healthy","checks":{...}}` |
| JSON | `camelCase`, UTF-8, `Content-Type: application/json` |
| Fechas | ISO-8601 UTC (`2026-11-16T18:00:00Z`) |
| Dinero | número decimal con punto decimal (`55.50`), moneda `MXN` |
| Identificadores | `ObjectId` de MongoDB serializado como **string** de 24 hex (`6afb4bf7b74aeb07483052d1`) |

Reglas de transporte:

- **Siempre HTTPS.** El campo `servers` del OpenAPI declara `https://3.129.142.54.nip.io`; la app móvil no debe construir URLs a partir del esquema con el que llegó la petición.
- **Autenticación:** `Authorization: Bearer <accessToken>` en toda ruta autenticada. El token se obtiene en `POST /api/v1/auth/login`.
- **Errores:** todas las respuestas de error usan el contrato único `{correlationId, status, code, message}`. `correlationId` es el `TraceIdentifier` de la petición: debe incluirse en los reportes.
- **Rate limits:** distribuidos en Redis y **fail-closed** (si Redis no responde, la operación se rechaza). Al recibir `429` hay que esperar la ventana indicada en la cabecera del límite.

| Política | Límite | Ventana | Partición |
|---|---|---|---|
| `auth-register` | 5 | 900 s | IP |
| `auth-login` | 10 (IP) / 5 (correo) | 900 s | IP y correo |
| `catalog-public` | 120 | 60 s | IP |
| `catalog-write` | 30 | 60 s | usuario |
| `order-create` | 10 | 60 s | usuario |
| `order-read` | 60 | 60 s | usuario |
| `order-write` | 30 | 60 s | usuario |
| `order-cancel` | 10 | 60 s | usuario |
| `order-delivery-token` | 5 | 300 s | usuario |
| `order-delivery-confirm` | 20 | 60 s | usuario |
| `seller-me` / `seller-write` | 60 / 30 | 60 s | usuario |
| `admin-users` | 30 | 60 s | usuario |

## 2. Autenticación (API-001, API-002, API-004, API-006)

### 2.1 `POST /api/v1/auth/register` → `202`

```json
{ "email": "alumna@uttt.edu.mx", "password": "Clave-de-prueba-1", "displayName": "Alumna" }
```

```json
{ "message": "Si el registro puede procesarse, recibirás instrucciones para verificar tu correo." }
```

`202` es genérico a propósito: no revela si el correo ya existe. La verificación la hace **Supabase** (el móvil usa `verifyOtp`/`resend`); el backend no envía correos.

Errores: `400 VALIDATION_ERROR`, `413` (cuerpo mayor a 8 KB), `422 INSTITUTIONAL_EMAIL_REQUIRED` (el correo no es institucional), `429 RATE_LIMITED`, `503 AUTH_UNAVAILABLE`.

### 2.2 `POST /api/v1/auth/login` → `200`

```json
{ "email": "alumna@uttt.edu.mx", "password": "Clave-de-prueba-1" }
```

```json
{
  "accessToken": "eyJhbGciOi...",
  "expiresIn": 3600,
  "tokenType": "Bearer",
  "user": { "id": "665f1f77bcf86cd799439001", "roles": ["Buyer"], "accountStatus": "Active" }
}
```

Errores: `400 VALIDATION_ERROR`, `401 INVALID_CREDENTIALS`, `429 RATE_LIMITED`, `503 AUTH_UNAVAILABLE`.

### 2.3 `GET /api/v1/auth/me` → `200` (Bearer)

```json
{
  "id": "665f1f77bcf86cd799439001",
  "email": "alumna@uttt.edu.mx",
  "displayName": "Alumna",
  "roles": ["Buyer"],
  "accountStatus": "Active"
}
```

### 2.4 `POST /api/v1/auth/logout` → `204` (Bearer)

El móvil envía el bearer vigente. El backend cierra la familia local en Redis, revoca la generación de acceso hasta `exp` y solicita a Supabase `scope=local`. `204` confirma ambos cierres; `503` indica cierre no confirmado. Expo borra sus credenciales incluso ante fallo. Para renovar sin SDK, ver la [ficha de renovación](../specs/bloque-2-funcionalidades/mobile-session-refresh/spec.md).

Errores: `401 UNAUTHORIZED` si falta el header, el JWT es inválido, expiró o ya fue revocado; `503 AUTH_UNAVAILABLE` si Redis no está disponible.

### 2.5 `GET /api/v1/users/me` → `200` (Bearer) · `PATCH /api/v1/users/me` → `200`

```json
{
  "id": "665f1f77bcf86cd799439001",
  "displayName": "Alumna",
  "email": "alumna@uttt.edu.mx",
  "phone": "1234567890",
  "avatarUrl": null,
  "roles": ["Buyer"]
}
```

`PATCH` acepta **solo** `displayName` y `phone` (whitelist estricta; cualquier otro campo → `400 VALIDATION_ERROR`). `avatarUrl` sigue siendo `null`: el perfil no integra todavía Media de avatar (Media solo se usa para imágenes de producto, §4.7).

## 3. Vendedores (API-008, API-009, API-010, API-039)

### 3.1 `POST /api/v1/sellers/activation-requests` → `201` (Bearer, cuenta `Active`)

```json
{ "storeName": "Puesto de la Alumna", "description": "Tacos y bebidas", "phone": "55 1234 5678" }
```

```json
{
  "sellerId": "665f1a108b3f2a0012ab34c1",
  "storeName": "Puesto de la Alumna",
  "description": "Tacos y bebidas",
  "phone": "55 1234 5678",
  "status": "Active",
  "isActive": true,
  "roles": ["Buyer", "Seller"],
  "createdAt": "2026-11-16T18:00:00Z",
  "updatedAt": "2026-11-16T18:00:00Z"
}
```

**Autoactivación**: no existe aprobación administrativa. Al completar `storeName`, `description` y `phone`, el vendedor queda `Active` y recibe el rol `Seller` en el perfil local. Repetir la llamada devuelve `200` con el mismo perfil.

El cuerpo acepta **solo** `storeName` (1..100), `description` (1..500) y `phone` (3..32). Los nombres antiguos `businessName` y `pickupPoint` ya **no** se aceptan (`400 VALIDATION_ERROR`). El `phone` es el contacto del negocio: el backend lo guarda internamente como punto de recogida del pedido, así que es el dato que el comprador ve en el pedido.

Errores: `400 VALIDATION_ERROR`, `401`, `403 ACCOUNT_NOT_ACTIVE`, `404`, `429`, `503`.

### 3.2 `GET /api/v1/sellers/me` · `PATCH /api/v1/sellers/me` → `200` (Bearer)

Mismo cuerpo que la activación (`storeName`, `description`, `phone`, `status`, `isActive`, `roles`, `createdAt`, `updatedAt`). Tras la activación, `GET /sellers/me` responde `200` con el perfil del negocio activo (`status: "Active"`, `isActive: true`), de modo que el frontend puede validar permisos de inmediato; si el usuario no es vendedor responde `404 SELLER_PROFILE_NOT_FOUND`.

`PATCH` acepta solo `storeName`, `description` y `phone` (los campos omitidos se conservan); nunca `roles`, `sellerId`, `status` ni `version`. `409 SELLER_CONFLICT` indica que el perfil cambió y hay que releerlo.

### 3.3 `GET /api/v1/sellers/{sellerId}` → `200` (público)

```json
{
  "sellerId": "665f1a108b3f2a0012ab34c1",
  "displayName": "Puesto de la Alumna",
  "ratingAverage": null,
  "ratingCount": null,
  "isActive": true
}
```

Los ratings son `null` porque el módulo de Reseñas no existe (fail-open, sin inventar puntuaciones). No se exponen datos de contacto ni la lista de productos.

## 4. Catálogo (API-011 a API-015, API-019)

### 4.1 `GET /api/v1/categories` → `200` (público)

Respuesta real de la instancia tras el seeding:

```json
{
  "items": [
    { "id": "6afb4bf7b74aeb07483052d1", "name": "Comida Preparada", "sortOrder": 10 },
    { "id": "6afb4bf7b74aeb07483052d2", "name": "Bebidas", "sortOrder": 20 },
    { "id": "6afb4bf7b74aeb07483052d3", "name": "Snacks", "sortOrder": 30 }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 3
}
```

Las categorías base se siembran de forma idempotente en la instancia (`CATALOG_SEED_ENABLED=true`): el `upsert` es por `normalizedName`, así que repetirlo nunca duplica ni altera el `id`.

### 4.2 `GET /api/v1/products` → `200` (público)

Parámetros: `search`, `categoryId`, `minPrice`, `maxPrice`, `page` (≥1), `pageSize` (1..50), `sortBy` (`createdAtDesc`, `priceAsc`, `priceDesc`, `nameAsc`).

```json
{
  "items": [
    {
      "id": "6afb4c1a8b3f2a0012ab34d0",
      "sellerId": "665f1a108b3f2a0012ab34c1",
      "sellerDisplayName": "Puesto de la Alumna",
      "name": "Tacos de pastor (3 pza)",
      "description": "Tacos con piña",
      "ingredients": ["Piña", "Cilantro"],
      "categoryId": "6afb4bf7b74aeb07483052d1",
      "categoryName": "Comida Preparada",
      "price": 55.50,
      "stock": 10,
      "status": "Active",
      "isAvailable": true,
      "ratingAverage": null,
      "ratingCount": null,
      "createdAt": "2026-11-16T18:00:00Z",
      "updatedAt": "2026-11-16T18:00:00Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

Solo se listan productos `Active` de vendedores `Active` con categoría activa. `ratingAverage`/`ratingCount` son `null` (no existe Reviews). Errores: `400 VALIDATION_ERROR`, `429`, `503 CATALOG_UNAVAILABLE`.

### 4.3 `GET /api/v1/products/{productId}` → `200` (público)

Mismo objeto `ProductResponse`. `404 PRODUCT_NOT_FOUND` si el producto no existe, no está disponible o es de otro vendedor no visible; `400 INVALID_PRODUCT_ID` si el id no es un ObjectId de 24 hex.

### 4.4 `POST /api/v1/products` → `201` (Bearer, rol `Seller`)

```json
{
  "name": "Tacos de pastor (3 pza)",
  "description": "Tacos con piña",
  "ingredients": ["Piña", "Cilantro"],
  "categoryId": "6afb4bf7b74aeb07483052d1",
  "price": 55.50,
  "stock": 10,
  "mediaAssetId": "507f1f77bcf86cd799439011"
}
```

El cliente **no** envía `sellerId`, `status`, `version` ni `categoryName`: el backend los deduce (el vendedor del token, la categoría enviada). Errores: `400 VALIDATION_ERROR`, `401`, `403 SELLER_ROLE_REQUIRED` / `SELLER_ACCOUNT_NOT_ACTIVE`, `404 CATEGORY_NOT_FOUND`, `422 IMAGE_NOT_AVAILABLE` / `IMAGE_NOT_APPROVED`, `429`, `503 MEDIA_PROMOTION_FAILED` / `CATALOG_UNAVAILABLE`.

`mediaAssetId` es **opcional**: si se omite, el producto se publica sin foto. Si se envía, debe ser un asset propio en estado `Approved` (ver §4.7); de lo contrario responde `422 IMAGE_NOT_APPROVED`. El campo legado `imageUrl` solo se acepta en `null` o ausente: cualquier valor no vacío responde `422 IMAGE_NOT_AVAILABLE`. La app móvil nunca construye URLs de imagen ni envía `imageUrl` con valor.

### 4.5 `PATCH /api/v1/products/{productId}` → `200` (Bearer, dueño)

```json
{ "name": "Tacos de pastor (4 pza)", "price": 59.50, "stock": 8, "ingredients": ["Piña"], "description": "Tacos con piña" }
```

Solo el dueño (verificado por recurso). `409 PRODUCT_CONFLICT` si el `version` quedó desactualizado: releer y reintentar.

`PATCH` también acepta `mediaAssetId` para **agregar**, **reemplazar** (`"mediaAssetId": "<otro asset propio Approved>"`) o **quitar** (`"mediaAssetId": null`) la foto; omitirlo conserva la imagen actual. El asset debe ser propio y `Approved`, igual que en `POST` (`422 IMAGE_NOT_APPROVED` en caso contrario). No acepta `categoryId`, `sellerId`, `status` ni `version` (whitelist estricta → `400 VALIDATION_ERROR`).

### 4.6 `PATCH /api/v1/products/{productId}/availability` → `200` (Bearer, dueño)

```json
{ "status": "Paused" }
```

`Active` publica y `Paused` pausa la publicación. Pausar **nunca** altera el stock.

### 4.7 Imágenes de producto: Media + S3 + Rekognition

Base: `https://3.129.142.54.nip.io`. Todas las rutas de Media requieren `Authorization: Bearer <accessToken>` y un perfil `AccountStatus = "Active"` con rol `Seller` y `sellerId` (ver §3.1). Sin rol de vendedor: `403 SELLER_ROLE_REQUIRED`. La imagen se sube **directo a S3**; el backend nunca recibe bytes ni URLs del cliente.

**Paso 1 — Solicitar intención de subida** (`POST /api/v1/media/upload-url` → `201`)

```json
{ "fileName": "producto.jpg", "mimeType": "image/jpeg", "size": 350000 }
```

Reglas: `fileName` 1..200 con extensión coherente con el MIME; `mimeType` ∈ `image/jpeg`, `image/png`, `image/webp`; `size` entre 1 y 4 000 000 bytes inclusivos.

```json
{
  "mediaAssetId": "507f1f77bcf86cd799439011",
  "uploadUrl": "<PRESIGNED_PUT_URL>",
  "expiresAt": "2026-12-08T18:05:00Z",
  "headers": { "Content-Type": "image/jpeg" }
}
```

**Paso 2 — Subir a S3.** Hacer `PUT` directo al `uploadUrl` con el **mismo** `Content-Type` devuelto en `headers` y los bytes exactos declarados. La URL caduca a los 5 minutos.

**Paso 3 — Confirmar y moderar** (`POST /api/v1/media/{mediaAssetId}/complete` → `200`, sin body; o `POST /api/v1/media/confirm` → `200` con body `{ "mediaAssetId": "..." }`).

```json
{ "mediaAssetId": "507f1f77bcf86cd799439011", "status": "Approved" }
```

Estados posibles: `PendingUpload`, `PendingModeration`, `Approved`, `Rejected`, `ProcessingFailed`. La confirmación es idempotente: repetirla devuelve el estado vigente. `Rejected` (contenido no seguro) y `ProcessingFailed` (fallo de moderación/almacenamiento) son **fail-closed**: no se publica la imagen; se debe subir otra.

**Paso 4 — Consultar el asset** (`GET /api/v1/media/{mediaAssetId}` → `200`)

```json
{
  "mediaAssetId": "507f1f77bcf86cd799439011",
  "status": "Approved",
  "imageUrl": "<PRESIGNED_GET_URL>",
  "imageUrlExpiresAt": "2026-12-08T18:05:00Z"
}
```

`imageUrl`/`imageUrlExpiresAt` son `null` salvo en `Approved`; la URL GET caduca a los 5 minutos y **no debe cachearse**. Otro propietario recibe `404 ASSET_NOT_FOUND`.

**Paso 5 — Enlazar al producto.** `POST /api/v1/products` y `PATCH /api/v1/products/{productId}` aceptan `mediaAssetId` propio y `Approved` (ver §4.4 y §4.5). La respuesta pública del producto solo expone `imageUrl` + `imageUrlExpiresAt` presignados; nunca `mediaAssetId`. Sin foto, ambos campos de imagen son `null`.

Errores reales de Media:
- `400 VALIDATION_ERROR` (metadatos o `mediaAssetId` inválido en `confirm`)
- `401 UNAUTHORIZED`
- `403 SELLER_ROLE_REQUIRED`
- `404 ASSET_NOT_FOUND`
- `409 MEDIA_OBJECT_NOT_UPLOADED`
- `422 MEDIA_SIZE_MISMATCH`
- `422 MEDIA_MIME_MISMATCH`
- `422 MEDIA_CONTENT_INVALID`
- `429 RATE_LIMITED`
- `503 MEDIA_STORAGE_UNAVAILABLE`
- `503 MEDIA_UNAVAILABLE`

La moderación la ejecuta Amazon Rekognition con `MODERATION_MIN_CONFIDENCE` (por defecto `75`). El código, el contrato OpenAPI y las pruebas locales están implementados; una llamada controlada al proveedor real y la validación de IAM/S3 siguen siendo evidencia externa pendiente. La app no debe prometer `Approved` antes de recibir esa respuesta del backend.

### 4.8 Generación asistida de descripción: Amazon Bedrock

La ruta genera una propuesta editable para un vendedor activo. No crea ni modifica el producto y no guarda el texto automáticamente. La app debe mostrar `suggestedDescription` en un campo editable y guardar el valor final con `POST /api/v1/products` o `PATCH /api/v1/products/{productId}`.

**Request exacto recomendado para Expo/React Native** (`POST /api/v1/products/generate-description`):

```json
{
  "name": "Tacos de pastor",
  "ingredients": ["Piña", "Cilantro", "Cebolla"],
  "tone": "friendly"
}
```

`name` es obligatorio y admite 1..120 caracteres; `ingredients` es opcional, con máximo 20 elementos de 1..60 caracteres; `tone` es opcional y admite `neutral`, `friendly` o `concise` (`neutral` por defecto). Los campos desconocidos se rechazan. El backend también conserva `categoryId` como campo opcional compatible con OpenAPI, pero la app puede omitirlo.

Respuesta `200`:

```json
{
  "suggestedDescription": "Tacos de pastor con piña, cilantro y cebolla, preparados al momento.",
  "model": "us.amazon.nova-lite-v1:0",
  "generatedAt": "2026-12-08T18:00:00Z"
}
```

La generación usa el perfil de inferencia cross-region `us.amazon.nova-lite-v1:0`, con región configurada `us-east-2`, límite de 8 segundos y rate limit Redis de 10 solicitudes por vendedor cada 60 segundos.

| HTTP | Código actual | Manejo en la app |
|---|---|---|
| `400` | `VALIDATION_ERROR` | Corregir campos, tipos y longitudes; no reintentar automáticamente. Si el cliente usa `INVALID_REQUEST` como alias visual, debe conservar el `code` recibido para diagnóstico. |
| `401` | `UNAUTHORIZED` | Renovar la sesión mediante Supabase o pedir inicio de sesión; no enviar el request sin Bearer válido. |
| `403` | `SELLER_ROLE_REQUIRED` o `SELLER_ACCOUNT_NOT_ACTIVE` | Mostrar que la función requiere cuenta activa con rol Vendedor; no permitir publicar desde esta respuesta. |
| `429` | `RATE_LIMITED` | Respetar `Retry-After` si existe y mostrar una espera; no ejecutar reintentos en bucle. |
| `503` | `AI_DESCRIPTION_UNAVAILABLE` | Activar inmediatamente el editor manual y permitir guardar la descripción escrita por el vendedor. |

Todos los errores usan `{ "correlationId", "status", "code", "message" }`. La respuesta de Bedrock es asistiva: el texto nunca sustituye las validaciones de Catalog ni se publica sin una acción explícita del vendedor.

### 4.9 Moderación de texto (Amazon Bedrock Guardrails)

**Estado:** activa en producción desde el PR #103 (commit `023efad`, 2026-12-09).

Antes de guardar o devolver texto escrito por vendedores o sugerido por IA, el backend lo revisa. Si el texto no cumple las normas, la operación **no se realiza** y la respuesta indica el campo exacto para que la app lo resalte sin borrar el formulario.

**Endpoints y campos revisados**

| Endpoint | Campos |
|---|---|
| `POST /api/v1/products` (`201`) | `name`, `description`, `ingredients[i]` |
| `PATCH /api/v1/products/{productId}` (`200`) | Solo los campos enviados en el PATCH |
| `POST /api/v1/products/generate-description` (`200`) | Entrada: `name`, `ingredients[i]`. Salida: `generatedDescription` |
| `POST /api/v1/sellers/activation-requests` (`201`) | `storeName`, `description` |
| `PATCH /api/v1/sellers/me` (`200`) | Solo los campos enviados: `storeName`, `description` |

`ingredients[i]` usa el índice del arreglo que enviaste. `phone` no se revisa.

**Rechazo: `422` con `code: "CONTENT_MODERATION_REJECTED"`**

```json
{
  "correlationId": "req-…",
  "status": 422,
  "code": "CONTENT_MODERATION_REJECTED",
  "message": "El contenido no cumple las normas de la comunidad. Revisa los campos marcados.",
  "rejectedFields": [
    { "field": "ingredients[1]", "message": "Un ingrediente contiene lenguaje no permitido. Corrígelo para continuar." }
  ]
}
```

- `rejectedFields` trae **todos** los campos rechazados. Resáltalos con su `message` debajo del input.
- `rejectedFields` siempre aparece en estos `422`. Si el `422` no es un rechazo de texto (por ejemplo `IMAGE_NOT_APPROVED`), vale `[]` y `code` conserva su valor original.

**Servicio no disponible: `503` con `code: "TEXT_MODERATION_UNAVAILABLE"`**

```json
{
  "correlationId": "req-…",
  "status": 503,
  "code": "TEXT_MODERATION_UNAVAILABLE",
  "message": "No pudimos revisar el contenido en este momento. Intenta de nuevo en unos minutos."
}
```

Nada se guardó. Conserva el formulario y ofrece reintentar. La moderación falla cerrada: nunca publica texto sin revisar.

**Ejemplos para pruebas en Expo**

Los ejemplos siguientes muestran la forma del contrato. Los filtros y la lista de palabras se verificaron contra AWS con `ApplyGuardrail`: la comida legítima devuelve `NONE` y los insultos devuelven `GUARDRAIL_INTERVENED`. Las variantes con números y separadores las bloquea el backend al normalizar el texto. Úsalos para construir la UI.

| Payload | Resultado esperado |
|---|---|
| `name: "Tacos de lengua"`, `ingredients: ["Pollo", "Huevos", "Chile", "Chorizo"]` | `201` |
| `name: "Pollo al horno"` | `201` |
| `ingredients: ["Queso", "p3nd3j0"]` (leetspeak) | `422`, `rejectedFields: [{ "field": "ingredients[1]" }]` |
| `name: "P.E.N.D.E.J.O"` (separadores) | `422`, `rejectedFields: [{ "field": "name" }]` |

**Notas**

- Si el servicio de moderación no está disponible, las rutas de la tabla responden `503 TEXT_MODERATION_UNAVAILABLE` (fallo cerrado).
- El `correlationId` sirve para soporte; no lo muestres como error de usuario.


### Verificación en vivo en producción (2026-12-09)

Ejecutada con una cuenta de vendedor del propietario contra `POST /api/v1/products/generate-description`. Ese endpoint no persiste nada, así que no hubo datos que limpiar.

| Caso | Entrada | Resultado observado |
|---|---|---|
| Aprobado (comida legítima) | `name: "Tacos de lengua"`, `ingredients: ["Pollo","Huevos","Chile","Chorizo"]` | `200`, `suggestedDescription` generada, `model: us.amazon.nova-lite-v1:0` |
| Rechazado (leetspeak en ingrediente) | `ingredients: ["Queso","p3nd3j0"]` | `422`, `code: CONTENT_MODERATION_REJECTED`, `rejectedFields: [{"field":"ingredients[1]"}]` |
| Rechazado (separadores en nombre) | `name: "P.E.N.D.E.J.O"` | `422`, `code: CONTENT_MODERATION_REJECTED`, `rejectedFields: [{"field":"name"}]` |

No se observó el `503 TEXT_MODERATION_UNAVAILABLE` en producción: solo se produce si el guardrail no responde, y no se provocó ese fallo. Su contrato se verifica con pruebas de integración.

## 5. Pedidos (API-023 a API-029)

Compra directa e individual: **no hay carrito** y **no hay pasarela de pago**. El único método de pago es `Cash` en el campus.

### 5.0 Flujo de estados y quién puede actuar

```
Pending ──(vendedor, API-027)──> Accepted ──(vendedor, API-027)──> InPreparation ──(vendedor, API-027)──> Ready
   │                                                                                                    │
   │(comprador, API-026)                                                                                │(vendedor, API-029 + token)
   ▼                                                                                                    ▼
CancelledByBuyer                                                                                     Delivered
Pending ──(vendedor, API-027)──> Rejected
```

- Solo el **vendedor del pedido** ejecuta API-027 y API-029; solo el **comprador** ejecuta API-026 y API-028.
- Un tercero recibe `404 ORDER_NOT_FOUND` (no se revela la existencia); la contraparte del pedido recibe `403 ORDER_FORBIDDEN`.
- `Accepted → CancelledByBuyer` está **prohibido**: responde `409 ORDER_STATE_CONFLICT`.
- `Delivered` **solo** se alcanza con API-029 (token de entrega); API-027 no puede fijarlo.

### 5.1 `POST /api/v1/orders` → `201` (Bearer, cuenta `Active`)

```json
{ "productId": "6afb4c1a8b3f2a0012ab34d0", "quantity": 2, "notes": "Sin cebolla, por favor" }
```

`notes` es **opcional**: una nota del comprador para el vendedor, máximo **250 caracteres** (se recorta al trimear; vacía o ausente se guarda como `null`).

Cabecera opcional de idempotencia (recomendada para reintentos de red): un UUID v4 **único por intento de compra**, que el móvil genera y conserva entre reintentos de la misma operación.

```
Idempotency-Key: <uuid-v4-unico-por-intento>
```

```json
{
  "orderId": "6afb4d2b8b3f2a0012ab34d1",
  "productId": "6afb4c1a8b3f2a0012ab34d0",
  "productName": "Tacos de pastor (3 pza)",
  "sellerId": "665f1a108b3f2a0012ab34c1",
  "buyerId": "665f1f77bcf86cd799439001",
  "quantity": 2,
  "unitPrice": 55.50,
  "totalAmount": 111.00,
  "currency": "MXN",
  "paymentMethod": "Cash",
  "status": "Pending",
  "pickupPoint": "Biblioteca central",
  "deliveredAt": null,
  "completedAt": null,
  "createdAt": "2026-11-16T18:00:00Z",
  "updatedAt": "2026-11-16T18:00:00Z",
  "version": 0,
  "notes": "Sin cebolla, por favor"
}
```

Reglas que la app móvil debe respetar:

- El cuerpo acepta **solo** `productId`, `quantity` y `notes`. Enviar `price`, `total`, `totalAmount`, `sellerId`, `buyerId`, `buyerUserId`, `status`, `paymentMethod`, `currency`, `version` o `roles` → `400 VALIDATION_ERROR`.
- El **total lo calcula el servidor** (`unitPrice` vigente × `quantity`); el cliente nunca decide el precio.
- La compra **reserva stock** de forma atómica: si no hay existencias suficientes → `400 INSUFFICIENT_STOCK` y no se crea el pedido.
- `quantity` entre 1 y 50; `productId` con 24 hex.
- Repetir la misma `Idempotency-Key` del mismo comprador con el mismo `productId`, `quantity` y `notes` devuelve `200` con el pedido ya creado (no `201`) y **no** reserva stock otra vez.
- Las claves de idempotencia **no expiran**. El móvil debe conservar la misma clave mientras reintenta la misma compra y no reutilizarla para otra compra.
- Reutilizar una clave con distinto `productId`, `quantity` o `notes` devuelve `409 IDEMPOTENCY_KEY_REUSED`; genera una clave nueva solo para una compra diferente.
- Estados: el pedido nace `Pending`; las transiciones las hace el vendedor con API-027 y la entrega se confirma con API-029 (ver 5.4..5.7).

Errores: `400 VALIDATION_ERROR` / `400 INSUFFICIENT_STOCK`, `401`, `403 ACCOUNT_NOT_ACTIVE`, `404 PRODUCT_NOT_FOUND`, `409 IDEMPOTENCY_KEY_REUSED`, `422 PRODUCT_NOT_AVAILABLE` (producto pausado, categoría inactiva o vendedor no activo), `429 RATE_LIMITED`, `503 ORDER_UNAVAILABLE`.

### 5.2 `GET /api/v1/orders/mine` → `200` (Bearer)

Parámetros: `page` (≥1), `pageSize` (1..50), `status` (opcional).

```json
{
  "items": [
    {
      "orderId": "6afb4d2b8b3f2a0012ab34d1",
      "productId": "6afb4c1a8b3f2a0012ab34d0",
      "productName": "Tacos de pastor (3 pza)",
      "sellerId": "665f1a108b3f2a0012ab34c1",
      "buyerId": "665f1f77bcf86cd799439001",
      "quantity": 2,
      "unitPrice": 55.50,
      "totalAmount": 111.00,
      "currency": "MXN",
      "status": "Pending",
      "role": "buyer",
      "createdAt": "2026-11-16T18:00:00Z",
      "notes": "Sin cebolla, por favor",
      "hasReview": false
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

Solo devuelve pedidos del comprador autenticado (el filtro por rol vendedor aún no existe). Cada ítem trae la relación completa: `orderId`, `productId`, `productName`, `sellerId`, `buyerId`, `quantity`, `unitPrice`, `totalAmount`, `currency`, `status`, `role`, `createdAt`, `notes` y `hasReview`.

**`hasReview` (booleano):** `true` si ya existe una reseña para ese `orderId` (API-030), `false` si no. Cuenta cualquier estado de moderación: un pedido reseñado no admite otra reseña, aunque la reseña esté oculta. Se resuelve en una sola consulta por página, así que el listado no hace una consulta por pedido. Úsalo para mostrar «Calificar» solo en pedidos `Delivered` con `hasReview: false`.

### 5.3 `GET /api/v1/orders/{orderId}` → `200` (Bearer, participante)

Devuelve el mismo objeto de `POST /orders` (`orderId`, `productId`, `productName`, `sellerId`, `buyerId`, `quantity`, `unitPrice`, `totalAmount`, `currency`, `paymentMethod`, `status`, `pickupPoint`, `deliveredAt`, `completedAt`, `createdAt`, `updatedAt`, `version`, `notes`, `hasReview`). `hasReview` tiene el mismo significado que en `/orders/mine`. En `POST /orders` siempre es `false`, porque el pedido recién creado no puede tener reseña. Solo lo leen el comprador o el vendedor del pedido; un tercero recibe `404 ORDER_NOT_FOUND` **sin** que se revele la existencia.

### 5.4 `POST /api/v1/orders/{orderId}/cancel` → `200` (Bearer, comprador)

Sin cuerpo de petición.

```json
{
  "orderId": "6afb4d2b8b3f2a0012ab34d1",
  "status": "CancelledByBuyer",
  "completedAt": "2026-11-16T18:10:00Z",
  "version": 1
}
```

- Solo el **comprador** y solo desde `Pending`; desde `Accepted` o cualquier otro estado → `409 ORDER_STATE_CONFLICT`.
- **Idempotente**: repetir la cancelación devuelve `200` con el estado vigente, sin duplicar auditoría ni devolver el stock dos veces.
- Libera el stock reservado del producto y fija `completedAt`.
- El vendedor recibe `403 ORDER_FORBIDDEN`; un tercero `404 ORDER_NOT_FOUND`.

Errores: `401`, `403 ACCOUNT_NOT_ACTIVE`/`403 ORDER_FORBIDDEN`, `404 ORDER_NOT_FOUND`, `409 ORDER_STATE_CONFLICT`, `429 RATE_LIMITED`, `503 ORDER_UNAVAILABLE`.

### 5.5 `PATCH /api/v1/orders/{orderId}/status` → `200` (Bearer, vendedor)

```json
{ "status": "Accepted", "version": 0 }
```

```json
{
  "orderId": "6afb4d2b8b3f2a0012ab34d1",
  "status": "Accepted",
  "version": 1,
  "updatedAt": "2026-11-16T18:05:00Z"
}
```

- Transiciones permitidas: `Pending→Accepted`, `Pending→Rejected`, `Accepted→InPreparation`, `InPreparation→Ready`.
- `version` es **obligatoria** y es la versión que el móvil leyó del pedido: sirve como control de concurrencia. Si otro actor cambió el pedido primero → `409 ORDER_VERSION_CONFLICT` (el móvil debe releer el pedido y reintentar con la nueva versión).
- `Delivered` y `CancelledByBuyer` **no** se pueden fijar por esta ruta → `409 ORDER_STATE_CONFLICT`.
- `Rejected` libera el stock reservado y fija `completedAt` (el pedido queda cerrado).
- El cuerpo acepta **solo** `status` y `version`; cualquier otro campo → `400 VALIDATION_ERROR`.
- El comprador recibe `403 ORDER_FORBIDDEN`; un tercero `404 ORDER_NOT_FOUND`.

Errores: `400 VALIDATION_ERROR`, `401`, `403 ACCOUNT_NOT_ACTIVE`/`403 ORDER_FORBIDDEN`, `404 ORDER_NOT_FOUND`, `409 ORDER_STATE_CONFLICT`, `409 ORDER_VERSION_CONFLICT`, `429 RATE_LIMITED`, `503 ORDER_UNAVAILABLE`.

### 5.6 `POST /api/v1/orders/{orderId}/delivery-token` → `201` (Bearer, comprador)

Sin cuerpo de petición. Solo con el pedido en `Ready`.

```json
{
  "orderId": "6afb4d2b8b3f2a0012ab34d1",
  "token": "<token-base64url-de-43-caracteres>",
  "expiresAt": "2026-11-16T18:25:00Z"
}
```

- El token es de un solo uso, tiene **43 caracteres** en base64url (32 bytes aleatorios) y **caduca a los 15 minutos** (`expiresAt`).
- Pedir un token nuevo **invalida** el anterior: el móvil debe usar siempre el último recibido.
- El backend guarda **solo** el hash del token; el token en claro nunca se devuelve en el detalle del pedido ni se registra en logs.
- El **QR lo genera el móvil** a partir de `token` (el backend no genera imágenes).
- Desde un estado distinto de `Ready` → `409 ORDER_STATE_CONFLICT`; el vendedor recibe `403 ORDER_FORBIDDEN`; un tercero `404 ORDER_NOT_FOUND`.

Errores: `401`, `403 ACCOUNT_NOT_ACTIVE`/`403 ORDER_FORBIDDEN`, `404 ORDER_NOT_FOUND`, `409 ORDER_STATE_CONFLICT`, `429 RATE_LIMITED`, `503 ORDER_UNAVAILABLE`.

### 5.7 `POST /api/v1/orders/{orderId}/delivery-confirmations` → `200` (Bearer, vendedor)

```json
{ "token": "<token-base64url-de-43-caracteres>" }
```

```json
{
  "orderId": "6afb4d2b8b3f2a0012ab34d1",
  "status": "Delivered",
  "deliveredAt": "2026-11-16T18:20:00Z",
  "version": 5
}
```

- Solo el **vendedor del pedido** confirma la entrega en efectivo (BR-003): el comprador recibe `403 ORDER_FORBIDDEN` y un tercero `404 ORDER_NOT_FOUND`.
- El token debe ser el vigente emitido por API-028: si falta o no coincide → `422 DELIVERY_TOKEN_INVALID`; si expiró → `422 DELIVERY_TOKEN_EXPIRED`; si ya se usó → `409 DELIVERY_TOKEN_ALREADY_USED`.
- El token se marca como usado de forma atómica: **no se puede reutilizar** para una segunda entrega.
- Fija `deliveredAt` y `completedAt`, confirma el stock (la reserva pasa a venta) y el pedido queda en `Delivered`.
- Si otro actor cambió el pedido mientras tanto → `409 ORDER_VERSION_CONFLICT` o `409 ORDER_STATE_CONFLICT`.

Errores: `400 VALIDATION_ERROR`, `401`, `403 ACCOUNT_NOT_ACTIVE`/`403 ORDER_FORBIDDEN`, `404 ORDER_NOT_FOUND`, `409 ORDER_STATE_CONFLICT`, `409 ORDER_VERSION_CONFLICT`, `409 DELIVERY_TOKEN_ALREADY_USED`, `422 DELIVERY_TOKEN_INVALID`, `422 DELIVERY_TOKEN_EXPIRED`, `429 RATE_LIMITED`, `503 ORDER_UNAVAILABLE`.

### 5.8 `GET /api/v1/sellers/me/orders` → `200` (Bearer, vendedor)

Query: `page` (≥1), `pageSize` (≤50) y `status` opcional (`Pending|Accepted|Rejected|InPreparation|Ready|Delivered|CancelledByBuyer`).

```json
{
  "items": [
    {
      "orderId": "6afb4d2b8b3f2a0012ab34d1",
      "buyerId": "6afb4a1c8b3f2a0012ab3310",
      "sellerId": "6afb4b5d8b3f2a0012ab3402",
      "productName": "Tacos de canasta",
      "unitPrice": 45.0,
      "quantity": 2,
      "totalAmount": 90.0,
      "status": "Pending",
      "role": "seller",
      "notes": null,
      "createdAt": "2026-11-18T17:05:00Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 3
}
```

- **Ficha nueva aprobada, implementada y probada (D-ORD-05, 2026-11-18)**: es la bandeja «Pedidos Recibidos» del vendedor; no es una de las 42 fichas del Excel. Evidencia: `GetSellerOrdersTests` y `SellerOrdersSecurityTests`.
- Cada item trae `role: "seller"`; el `sellerId` lo deriva el servidor del perfil autenticado (el cliente nunca lo envía).
- Solo el rol `Seller` con cuenta `Active`: sin rol → `403 SELLER_ROLE_REQUIRED`; cuenta inactiva → `403 SELLER_ACCOUNT_NOT_ACTIVE`.
- `/api/v1/orders/mine` **no cambia** (sigue siendo solo del comprador, `role: "buyer"`); para ver el detalle de un pedido ya recibido sigue existiendo `GET /api/v1/orders/{orderId}` (participantes; un tercero recibe `404`).
- Rate limit `order-read` (60/60 s) fail-closed: Redis caído → `503 ORDER_UNAVAILABLE`.

Errores: `400 VALIDATION_ERROR`, `401`, `403 SELLER_ROLE_REQUIRED`/`403 SELLER_ACCOUNT_NOT_ACTIVE`, `429 RATE_LIMITED`, `503 ORDER_UNAVAILABLE`.

## 6. Administración de cuentas (API-040)

### 6.1 `PATCH /api/v1/admin/users/{userId}/status` → `200` (Bearer, admin)

Solo una cuenta con rol `Admin` y estado `Active` puede cambiar el estado de otro usuario. El móvil administrativo envía únicamente el estado deseado:

```json
{ "accountStatus": "Suspended" }
```

La respuesta devuelve el estado efectivo:

```json
{ "userId": "665f1f77bcf86cd799439001", "accountStatus": "Suspended" }
```

Valores permitidos: `Active` y `Suspended`. Suspender revoca las sesiones activas, elimina los tokens de dispositivo y pausa los productos publicados del vendedor. Reactivar no vuelve a publicar productos automáticamente.

- El administrador no puede cambiar su propio estado: `409 ADMIN_SELF_STATUS_CHANGE_FORBIDDEN`.
- Repetir el estado `Suspended` es idempotente y responde `200`.
- Un usuario inexistente responde `404 USER_NOT_FOUND` sin revelar información adicional.
- La operación usa el rate limit `admin-user-status` (30/60 s por administrador) y requiere Redis; si Redis, MongoDB o la auditoría no están disponibles responde `503 DEPENDENCY_UNAVAILABLE`.
- Una sesión de usuario suspendido no puede iniciar sesión ni crear una nueva sesión; el backend responde `401`/`403` según la operación.

Errores: `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 FORBIDDEN`, `404 USER_NOT_FOUND`, `409 ADMIN_SELF_STATUS_CHANGE_FORBIDDEN`, `429 RATE_LIMIT_EXCEEDED`, `503 DEPENDENCY_UNAVAILABLE`.

## 5.9 Chat del pedido (API-037 y API-038)

### `GET /api/v1/orders/{orderId}/messages` → `200` (Bearer, comprador o vendedor)

Query: `page` (mínimo 1, por defecto 1) y `pageSize` (1..50, por defecto 20).

```json
{
  "items": [
    {
      "id": "665f1f77bcf86cd799439011",
      "authorId": "665f1f77bcf86cd799439001",
      "content": "Tu pedido estará listo pronto.",
      "createdAt": "2026-11-25T18:00:00Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

Solo pueden consultar el comprador o el vendedor asignado. Un tercero recibe `404 ORDER_NOT_FOUND` sin revelar la existencia del pedido. Los mensajes se ordenan por `createdAt` ascendente y luego por `id`.

### `POST /api/v1/orders/{orderId}/messages` → `201` (Bearer, comprador o vendedor)

El móvil debe enviar `Idempotency-Key` y únicamente el campo `content`:

```json
{ "content": "¿Ya está listo?" }
```

La respuesta contiene `id`, `authorId`, `content` y `createdAt`. El contenido se recorta, se elimina HTML/control characters y debe quedar entre 1 y 1000 caracteres. El servidor fija autor y fecha.

- Repetir la misma clave con el mismo contenido devuelve `201` sin duplicar.
- Reutilizar la clave con otro contenido devuelve `409 IDEMPOTENCY_KEY_REUSED`.
- Un pedido `Delivered`, `Rejected` o `CancelledByBuyer` devuelve `409 ORDER_CHAT_CLOSED`.
- Un tercero recibe `404 ORDER_NOT_FOUND`.
- Redis o MongoDB no disponibles devuelven `503 CHAT_UNAVAILABLE`.

La retención se implementa con el índice TTL `createdAt_ttl_3d` de MongoDB sobre `orderMessages.createdAt` (`expireAfterSeconds=259200`), no sobre `completedAt`: el historial se elimina aproximadamente tres días después de cada mensaje y MongoDB ejecuta la purga con su monitor TTL (~60 s). SignalR, notificaciones push y la verificación física de la purga en un entorno controlado quedan fuera de esta entrega.

## 5.10 Bandeja de notificaciones (API-035, API-036 y rutas de bandeja)

> Estado: API-035 y API-036 aprobadas. La bandeja (persistencia, `GET /unread-count`, `POST /read-all` y campos nuevos) está aprobada por el propietario el 2026-12-09; ver `specs/bloque-2-funcionalidades/notifications-inbox/spec.md`.

El comprador recibe un aviso en su bandeja cuando el vendedor cambia el pedido a `Accepted`, `InPreparation` o `Ready`. El aviso se guarda **aunque no haya token FCM o falle la push**; la push es un canal aparte.

### Endpoints

| Método y ruta | Uso | Éxito |
|---|---|---|
| `GET /api/v1/notifications?page=1&pageSize=20&unread=true` | Historial paginado, orden `createdAt` descendente | `200` |
| `PATCH /api/v1/notifications/{notificationId}/read` | Marca una notificación como leída (idempotente) | `200` |
| `GET /api/v1/notifications/unread-count` | Contador de no leídas | `200` |
| `POST /api/v1/notifications/read-all` | Marca todas las no leídas del usuario | `200` |

Todos requieren Bearer válido de una cuenta `Active`.

### Forma de una notificación

```json
{
  "notificationId": "665f1d408b3f2a0012ab34ce",
  "eventType": "order.ready",
  "title": "Pedido listo",
  "body": "Tu pedido está listo para recoger.",
  "data": { "eventType": "order.status.changed", "orderId": "order-1", "status": "Ready", "eventId": "order.status.changed:order-1:Ready" },
  "eventId": "order.status.changed:order-1:Ready",
  "orderId": "order-1",
  "orderStatus": "Ready",
  "createdAt": "2026-12-09T12:00:00Z",
  "readAt": null,
  "isRead": false
}
```

- `eventType` toma `order.accepted`, `order.in_preparation` u `order.ready`. `body` es el mensaje visible.
- `notificationId` es el identificador para `PATCH .../read`.
- `isRead` es `true` cuando `readAt` tiene valor. Las notificaciones anteriores a esta entrega pueden tener `eventId`, `orderId` y `orderStatus` en `null`.

### Listado y contador

`GET /api/v1/notifications` devuelve además `unreadCount` (no leídas del usuario, sin importar el filtro `unread`):

```json
{ "items": [], "page": 1, "pageSize": 20, "totalCount": 0, "unreadCount": 0 }
```

- `GET /api/v1/notifications/unread-count` → `{ "unreadCount": 3 }`.
- `POST /api/v1/notifications/read-all` → `{ "updatedCount": 3, "unreadCount": 0 }`. Solo afecta notificaciones del usuario autenticado.

### Errores

| HTTP | Código | Cuándo |
|---|---|---|
| `400` | `VALIDATION_ERROR` | Parámetros de paginación inválidos o `notificationId` malformado |
| `401` | `UNAUTHORIZED` | Sin Bearer válido |
| `403` | `ACCOUNT_NOT_ACTIVE` | Cuenta no activa |
| `404` | `NOTIFICATION_NOT_FOUND` | El aviso no existe **o pertenece a otro usuario** (misma respuesta en ambos casos) |
| `429` | `RATE_LIMITED` | Límite de consultas de bandeja alcanzado |
| `503` | `NOTIFICATION_UNAVAILABLE` | Dependencia no disponible; el límite de tasa es fail-closed |

### Reglas para la app móvil

- Muestra el contador con `unreadCount` del listado o con `GET .../unread-count`; no lo calcules en el cliente.
- Un aviso no leído pasa a leído con `PATCH .../read`; reintentar la misma llamada no falla.
- La bandeja solo guarda `Accepted`, `InPreparation` y `Ready`. Otros cambios de estado (`Delivered`, `Rejected`, `CancelledByBuyer`), los avisos de pedido creado y los de vendedor no aparecen aquí.
- No hay purga automática del historial en esta entrega; la retención queda pendiente de decisión.

## 7. Reseñas (API-030 y API-031)

### 6.1 Crear reseña

`POST /api/v1/orders/{orderId}/review` requiere Bearer y cuenta `Active`.
Solo el comprador del pedido puede crearla y únicamente cuando el pedido está
en `Delivered`. El servidor deriva vendedor y producto desde Orders.

```json
{ "rating": 5, "comment": "Excelente producto" }
```

`rating` acepta valores enteros de 1 a 5; `comment` es opcional y admite hasta
1000 caracteres. La respuesta `201` contiene `reviewId`, `sellerId`,
`productId`, `rating`, `comment` y `createdAt`. Un segundo intento para el
mismo pedido responde `409 REVIEW_ALREADY_EXISTS`.

El comentario se modera automáticamente con Amazon Bedrock Guardrails antes de
guardarse. Las críticas negativas legítimas (servicio lento, comida fría, sabor
malo) se publican; los insultos, amenazas, discriminación o contenido sexual,
incluidas las evasiones con números o símbolos, se rechazan:

```json
{
  "correlationId": "0HNEU7KQ3F5V2:00000011",
  "status": 422,
  "code": "CONTENT_MODERATION_REJECTED",
  "message": "El contenido no cumple las normas de la comunidad. Revisa los campos marcados.",
  "rejectedFields": [
    { "field": "comment", "message": "El comentario contiene lenguaje no permitido. Cámbialo para continuar." }
  ]
}
```

Si Guardrails no responde, el servidor falla cerrado: `503` con
`code: "TEXT_MODERATION_UNAVAILABLE"` y no guarda la reseña. Reintentar más
tarde es seguro, porque ninguna reseña queda a medias.

Errores de creación: `400 VALIDATION_ERROR` (rating fuera de rango),
`401 UNAUTHORIZED`, `403 ACCOUNT_NOT_ACTIVE`, `404 ORDER_NOT_FOUND` (pedido
inexistente, ajeno o no entregado), `409 REVIEW_ALREADY_EXISTS`,
`422 CONTENT_MODERATION_REJECTED`, `429 RATE_LIMITED`,
`503 TEXT_MODERATION_UNAVAILABLE` o `503 REVIEW_UNAVAILABLE`.

No hay edición ni borrado de reseñas desde la app: el contrato aprobado solo
cubre creación y lectura. Las reseñas ocultas o rechazadas por un administrador
dejan de aparecer en los listados y en los promedios.

### 6.2 Listar reseñas de vendedor

`GET /api/v1/sellers/{sellerId}/reviews?page=1&pageSize=20` es público. El
máximo de `pageSize` es 50 y el orden es más reciente primero.

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 0,
  "averageRating": null,
  "ratingBreakdown": { "one": 0, "two": 0, "three": 0, "four": 0, "five": 0 }
}
```

Las reseñas públicas no exponen comprador, pedido ni datos personales. Solo
aparecen reseñas con estado de moderación `APPROVED`; `averageRating`,
`totalCount` y la distribución usan únicamente esas reseñas. Sin reseñas
visibles, `averageRating` es `null` y los contadores son `0`. Errores:
`400 VALIDATION_ERROR` (ID o paginación inválidos), `429`, `503`.

### 6.3 Mis reseñas (vendedor autenticado)

`GET /api/v1/sellers/me/reviews?page=1&pageSize=20` requiere Bearer, cuenta
`Active` y rol `Seller`. El vendedor se resuelve desde su perfil local: el
cliente no envía ningún ID. Devuelve el mismo cuerpo que el listado público,
con las mismas reglas de visibilidad y paginación.

```json
{
  "items": [
    { "reviewId": "665f2b1e8b3f2a0012ab9001", "productId": "665f1c2e8b3f2a0012ab34cd",
      "rating": 2, "comment": "La comida llegó fría y tardó mucho", "createdAt": "2026-12-08T18:20:00Z" }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "averageRating": 2.00,
  "ratingBreakdown": { "one": 0, "two": 1, "three": 0, "four": 0, "five": 0 }
}
```

Errores: `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 ACCOUNT_NOT_ACTIVE`,
`403 SELLER_ROLE_REQUIRED` (cuenta sin rol de vendedor), `429 RATE_LIMITED`,
`503 REVIEW_UNAVAILABLE`.

## 8. Contrato único de error

```json
{
  "correlationId": "0HNEU7KQ3F5V2:00000003",
  "status": 400,
  "code": "INSUFFICIENT_STOCK",
  "message": "No hay existencias suficientes."
}
```

Códigos en uso: `VALIDATION_ERROR`, `UNAUTHORIZED`, `INVALID_CREDENTIALS`, `INSTITUTIONAL_EMAIL_REQUIRED`, `PROFILE_NOT_FOUND`, `ACCOUNT_NOT_ACTIVE`, `SELLER_ROLE_REQUIRED`, `SELLER_ACCOUNT_NOT_ACTIVE`, `SELLER_CONFLICT`, `SELLER_PROFILE_NOT_FOUND`, `PRODUCT_NOT_FOUND`, `CATEGORY_NOT_FOUND`, `INVALID_PRODUCT_ID`, `PRODUCT_CONFLICT`, `ORDER_NOT_FOUND`, `ORDER_FORBIDDEN`, `ORDER_STATE_CONFLICT`, `ORDER_VERSION_CONFLICT`, `ORDER_CHAT_CLOSED`, `IDEMPOTENCY_KEY_REUSED`, `ACTIVE_ORDER_CONFLICT`, `DELIVERY_TOKEN_INVALID`, `DELIVERY_TOKEN_EXPIRED`, `DELIVERY_TOKEN_ALREADY_USED`, `INSUFFICIENT_STOCK`, `PRODUCT_NOT_AVAILABLE`, `IMAGE_NOT_AVAILABLE`, `ADMIN_SELF_STATUS_CHANGE_FORBIDDEN`, `USER_NOT_FOUND`, `RATE_LIMITED`, `RATE_LIMIT_EXCEEDED`, `AUTH_UNAVAILABLE`, `CATALOG_UNAVAILABLE`, `ORDER_UNAVAILABLE`, `CHAT_UNAVAILABLE`, `SELLER_UNAVAILABLE`, `DEPENDENCY_UNAVAILABLE`, `ACCOUNT_DELETION_UNAVAILABLE`.

## 8. Flujo mínimo de integración

1. `POST /api/v1/auth/register` → `202`; el móvil pide a Supabase `verifyOtp`/`resend` con el correo `@uttt.edu.mx` confirmado.
2. `POST /api/v1/auth/login` → `200`; guardar `accessToken` (expira en 3600 s) y `user.roles`.
3. `GET /api/v1/categories` → `200`; usar los `id` de categoría al publicar productos.
4. Vendedor: `POST /api/v1/sellers/activation-requests` → `201` (autoactivación). Opcionalmente solicita Bedrock para una descripción editable. Para una foto: `POST /api/v1/media/upload-url` → `201`, `PUT` directo a S3, `POST /api/v1/media/{mediaAssetId}/complete` o `POST /api/v1/media/confirm` → `200` con el estado de moderación; solo con `status: "Approved"` continúa a `POST /api/v1/products` → `201` con `mediaAssetId`.
5. Comprador: `GET /api/v1/products?search=...` → `200`; `POST /api/v1/orders` → `201` con `Idempotency-Key`; `GET /api/v1/orders/mine` y `GET /api/v1/orders/{orderId}` → `200`.
6. Vendedor: `PATCH /api/v1/orders/{orderId}/status` → `200` con `{status, version}` siguiendo `Pending → Accepted → InPreparation → Ready`.
7. Comprador (pedido `Ready`): `POST /api/v1/orders/{orderId}/delivery-token` → `201`; el móvil dibuja el QR con `token` y se lo muestra al vendedor.
8. Vendedor (tras cobrar en efectivo): `POST /api/v1/orders/{orderId}/delivery-confirmations` → `200` con `{token}`; el pedido queda en `Delivered`.
9. Comprador (mientras el pedido siga en `Pending`): `POST /api/v1/orders/{orderId}/cancel` → `200`.

### Eliminación de cuenta

`DELETE /api/v1/users/me` no recibe body ni `userId`. Antes de solicitarlo, el móvil debe generar y conservar durante el flujo un UUID `X-Account-Deletion-Id` y un secreto aleatorio `X-Account-Deletion-Proof` de al menos 32 caracteres. El backend exige además un JWT cuya reautenticación (`auth_time`) tenga como máximo 15 minutos. Ante `204`, el móvil debe borrar el access token, refresh token, la prueba de operación y los datos locales de sesión. La operación devuelve `409 ACTIVE_ORDER_CONFLICT` si existen pedidos `Pending`, `Accepted`, `InPreparation` o `Ready`; devuelve `401 UNAUTHORIZED` para una sesión inválida, revocada o sin reautenticación reciente; `400 ACCOUNT_DELETION_HEADERS_REQUIRED` si faltan los headers; y `503 ACCOUNT_DELETION_UNAVAILABLE` si una dependencia no está disponible. El `503` puede incluir `operationId`, `state` y `stage`; la app debe conservar los headers y consultar `GET /api/v1/users/me/deletion/{operationId}` enviando el mismo `X-Account-Deletion-Proof`, sin repetir la acción destructiva a ciegas. La consulta no requiere el JWT revocado y devuelve estado, etapa, código técnico y `mediaPurge.status` (`NotQueued`, `Pending`, `Processing`, `Failed` o `Completed`) sin PII. `Completed` de la operación significa baja local y outbox encolado; solo `mediaPurge.status=Completed` confirma la purga física observada por Media. Orders e Identity coordinan la carrera mediante un fence distribuido, por lo que un pedido concurrente se rechaza o se detiene antes de reservar stock. El logout global de Supabase es best-effort y no se persiste ningún access token.

## 9. Límites conocidos (no confundir con fallos)

- **Imágenes de producto implementadas (Media + S3 + Rekognition)**: flujo `upload-url` → `PUT` directo a S3 → `complete`/`confirm` → `GET /media/{id}` → enlace con `mediaAssetId` en `POST`/`PATCH /products` (§4.7). `Approved` y `Rejected` son estados terminales de UI; `PendingUpload`, `PendingModeration` y `ProcessingFailed` requieren mostrar procesamiento o reintento. `avatarUrl` del perfil sigue en `null` porque no integra Media de avatar. La llamada real a Amazon Rekognition y la validación de IAM/S3 aún no tienen evidencia controlada en AWS.
- **Generación de descripción implementada localmente**: `POST /products/generate-description` devuelve una propuesta no persistida mediante Bedrock y permite fallback manual ante `503`. La invocación real en AWS y el despliegue de la política IAM permanecen pendientes de evidencia controlada.
- El logout cierra la sesión móvil vigente, no las demás sesiones del proveedor; el móvil siempre descarta sus tokens locales.
- **Sin reseñas**: `ratingAverage` y `ratingCount` son `null` en productos y vendedores.
- **Sin "mis productos" ni filtro `sellerId`**: el catálogo no permite filtrar por vendedor; está decidido para la siguiente iteración (el índice `sellerId_status` ya existe).
- **Sin eliminación de producto**: no hay DELETE.
- La eliminación de cuenta anonimiza el perfil local, pausa los productos del vendedor, encola la purga de assets S3, revoca el token actual y elimina los device tokens. No elimina pedidos compartidos ni reseñas o mensajes: Orders, Reviews y Chat deben aplicar sus propias políticas de anonimización/retención usando `deletedUserRef`.
- La eliminación real debe permanecer deshabilitada en móvil hasta validar en staging los fallos de MongoDB, Redis, Catalog, Supabase y S3. No mostrar éxito por una confirmación visual; el único éxito final de la solicitud es HTTP `204`.
- **Chat REST disponible; sin SignalR ni notificaciones push**: API-037/038 ya están desplegados; la Fase 2 de pedidos no emite push (D-ORD-15) y SignalR/FCM de chat quedan fuera de alcance.
- **Sin `role` en `/orders/mine`**: siempre `buyer`. El listado del vendedor es la ruta separada `GET /api/v1/sellers/me/orders` (§5.8) con `role: "seller"`, implementada y probada (D-ORD-05).
- **Sin reseñas tras la entrega**: la entrega no genera automáticamente una reseña (fase 06 pendiente).

## 10. Cambios incompatibles del contrato (v1.3, 2026-11-16)

Estos cambios son **rompientes** para el móvil y deben aplicarse en el mismo despliegue:

| Antes | Ahora | Dónde |
|---|---|---|
| `businessName` | `storeName` | `POST /sellers/activation-requests`, `GET/PATCH /sellers/me` |
| `pickupPoint` (en el vendedor) | `phone` | `POST /sellers/activation-requests`, `GET/PATCH /sellers/me` |
| `total` (contador de página) | `totalCount` | `GET /products`, `GET /categories`, `GET /orders/mine`, `GET /admin/users` |
| `buyerUserId` | `buyerId` | `POST /orders`, `GET /orders/{id}`, `GET /orders/mine` |
| `total` (importe del pedido) | `totalAmount` | `POST /orders`, `GET /orders/{id}`, `GET /orders/mine` |

Notes:

- `pickupPoint` **sigue existiendo** en la respuesta del **pedido** (`POST /orders`, `GET /orders/{id}`): es el punto de recogida que ve el comprador. Solo cambió el nombre del campo del **perfil del vendedor**.
- El `phone` del vendedor se guarda internamente como punto de recogida del pedido, así que el valor que el comprador ve en `pickupPoint` es el mismo `phone` que registró el vendedor.
- El OpenAPI vivo (`GET /openapi/v1.json`) ya publica estos esquemas con sus respuestas reales (200/201/4xx/5xx) para las rutas de vendedores, catálogo, pedidos y admin.

## 11. Recuperación de contraseña (forgot / reset)

Ficha: `specs/bloque-2-funcionalidades/password-recovery/spec.md` (aprobada por el propietario el 2026-12-10). Son rutas públicas nuevas; no cambian login, register, refresh, logout ni me.

### 11.1 Pedir el correo de recuperación

`POST /api/v1/auth/forgot-password`

```json
{ "email": "alumno@uttt.edu.mx" }
```

- `200` siempre que el correo sea válido y no haya límite: `{"message":"Si el correo está registrado, recibirás instrucciones para restablecer tu contraseña."}`. El mismo cuerpo se devuelve exista o no la cuenta. **No** muestres "correo no registrado" en la app.
- `400 VALIDATION_ERROR`: correo vacío o con formato inválido, o campos extra.
- `429 RATE_LIMITED`: demasiados intentos para esa IP o ese correo (3 por correo cada 15 min). Muestra "intenta más tarde".
- `503 AUTH_UNAVAILABLE`: el servicio no está disponible. Permite reintentar.

### 11.2 Definir la nueva contraseña

`POST /api/v1/auth/reset-password`

```json
{ "accessToken": "<access token de la sesión de recuperación>", "newPassword": "NuevaClave-2026" }
```

| Respuesta | Cuándo | Qué hace la app |
|---|---|---|
| `200` `{"message":"Contraseña actualizada. Inicia sesión de nuevo."}` | Contraseña cambiada | Lleva a la pantalla de inicio de sesión. No hay sesión nueva en esta respuesta |
| `400 WEAK_PASSWORD` | Supabase considera la contraseña débil | Muestra que la contraseña no cumple los requisitos |
| `400 VALIDATION_ERROR` | Contraseña vacía o solo espacios, token vacío, campos extra o misma contraseña | Muestra error de formulario |
| `401 INVALID_RESET_TOKEN` | Enlace expirado, usado o inválido | Pide solicitar un enlace nuevo (`forgot-password`) |
| `429 RATE_LIMITED` | Demasiados intentos desde esta IP | Reintentar más tarde |
| `503 AUTH_UNAVAILABLE` | Servicio no disponible | Permite reintentar sin borrar el formulario |

Tras un `200`, las sesiones del mismo usuario en otros dispositivos se cierran (logout global de Supabase, best-effort). Por eso la app debe pedir inicio de sesión de nuevo.

### 11.3 Enlace del correo y deep link (no implementado en el backend)

El backend **no** implementa el deep link. Lo que sí necesita la app:

1. Configura en Supabase (proyecto de staging primero) la URL de redirección de la app, por ejemplo `utttgo://reset-password`, en la lista de URLs permitidas. Después define el mismo valor en `SUPABASE_PASSWORD_RESET_REDIRECT_URL` del backend. Si está vacía, Supabase usa su Site URL, y eso no lleva a la app.
2. Con Expo, abre el enlace con `expo-linking` (`Linking.useURL()` o `Linking.addEventListener`) y lee el `access_token` del fragmento de la URL (`#access_token=...&type=recovery`). Verifica en Supabase el flujo que usa tu proyecto (implícito o PKCE). Este backend espera un **access token** en `reset-password`.
3. No registres el enlace completo ni el token en consola, analytics ni almacenamiento persistente. Úsalo una vez y descártalo.

Esta parte no se ha verificado con un proyecto Supabase real; antes de desplegarla, valida la plantilla de correo y la redirección en staging.

### 11.4 Probarlo en Expo y Supabase

1. Configura `SUPABASE_URL`, `SUPABASE_ANON_KEY` y `SUPABASE_PASSWORD_RESET_REDIRECT_URL` (opcional) en el `.env` local del backend, sin valores reales en Git.
2. Levanta el backend (`dotnet run --project src/UTTTGO.Api/UTTTGO.Api.csproj`) o usa el entorno de staging.
3. Solicita recuperación desde la app o con curl:

```powershell
curl.exe -s -X POST http://localhost:5000/api/v1/auth/forgot-password -H "Content-Type: application/json" -d "{\"email\":\"alumno@uttt.edu.mx\"}"
```

4. Abre el correo de prueba, toma el token del enlace y llama a `reset-password`. Compara con la tabla de §11.2.
5. Comprueba que `forgot-password` responde igual con un correo que no existe.

## 12. Límites conocidos de la recuperación

- Sin reglas locales de complejidad: el backend delega en Supabase y devuelve `WEAK_PASSWORD`.
- Tiempo de respuesta: un correo registrado puede tardar algo más que uno no registrado (Supabase envía correo solo al primero). La respuesta HTTP es idéntica.
- Sin Redis real en la CI local: la prueba de rate limit por correo (`PasswordRecoveryRateLimitTests`) necesita Docker.
