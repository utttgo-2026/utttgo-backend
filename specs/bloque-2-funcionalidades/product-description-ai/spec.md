# Generación de descripciones de producto con IA (Bedrock) · spec

> **PROPUESTA — PENDIENTE DE APROBACIÓN.** Este documento no implementa código ni crea `plan.md`/`task.md`. La ruta, el DTO y los límites son candidatos sujetos a aprobación por el flujo SDD del repositorio.

Estado de aprobación de la ficha: PROPUESTA — PENDIENTE DE APROBACIÓN
Estado operativo: NOT_IMPLEMENTED

## Identificación y autoridad

- Módulo propuesto: `Catalog` (con un puerto de IA en la capa de aplicación y un adaptador de Amazon Bedrock en infraestructura).
- **Ficha nueva**, fuera del inventario Excel de 42 fichas y de API-001..042. No se asigna número API ni se modifica el inventario.
- Autoridad: [Constitución](../../../docs/constitution.md) → esta ficha → `plan.md` → `task.md` → implementación. Mientras no se apruebe esta ficha, no se escribe código ni se publica ruta.
- Reglas existentes relacionadas: BR-006 (productos propios del vendedor), BR-009 (identidad/roles no se confían al cliente). No existe una BR específica de generación de texto con IA; su incorporación requiere decisión de producto.
- Referencia académica no vinculante: `docs/academic-requirements-phase-02.md` cita la sugerencia del PDF sobre una «función ML/IA generativa» en el alcance móvil; no es un contrato de backend ni aprueba esta ficha.

## Objetivo

Permitir que un **Seller activo** solicite una **descripción de producto propuesta por IA** y la reciba como texto **editable** antes de guardar. La sugerencia es asistiva y **no se persiste**: el vendedor la revisa, la ajusta y solo entonces usa `POST /api/v1/products` o `PATCH /api/v1/products/{productId}` para guardar la descripción como texto normal.

## Alcance

**Dentro del alcance (propuesto):**

- Generar únicamente el campo `description` de un producto.
- Actor único: `Seller` con `AccountStatus = "Active"` y `sellerId` en el perfil local.
- Entradas opcionales de contexto: nombre del producto, ingredientes y categoría, más un tono opcional.
- Respuesta con el texto sugerido; sin persistencia, sin crear ni modificar producto.
- Human-in-the-loop obligatorio: el cliente muestra el texto en un campo editable.

**Fuera del alcance (explícito):**

- No crea, actualiza, publica ni pausa productos; no sustituye `POST`/`PATCH`.
- No genera imágenes, precios, stock, categorías ni ingredientes finales.
- No es para `Buyer` ni `Admin`.
- No hay generación por lote, streaming, conversación ni memoria entre solicitudes.
- No se persiste el prompt ni la respuesta completa; solo metadatos técnicos de observabilidad.
- No incluye moderación automática de texto: hoy no existe en el código y requeriría su propia ficha.

## Propuesta de endpoint (candidato, no aprobado)

```
POST /api/v1/products/description-suggestions
Authorization: Bearer <accessToken>
Content-Type: application/json
```

Candidato elegido por coherencia con el prefijo `/api/v1` y kebab-case. Alternativas a decidir antes de aprobar: `POST /api/v1/sellers/me/products/description-suggestions` o una ruta de IA dedicada. **No implementar ninguna hasta que el contrato quede aprobado.**

## Contrato de entrada/salida (candidato)

### Request

```json
{
  "name": "Tacos de pastor (3 pza)",
  "ingredients": ["Piña", "Cilantro", "Cebolla"],
  "categoryId": "6afb4bf7b74aeb07483052d1",
  "tone": "friendly"
}
```

| Campo | Obligatorio | Regla propuesta |
|---|---|---|
| `name` | Sí | 1..120 caracteres tras `trim` |
| `ingredients` | No | máximo 20; cada uno 1..60 tras `trim` |
| `categoryId` | No | si se envía, `ObjectId` de 24 hex; no revela ni valida existencia en esta ruta |
| `tone` | No | enum propuesto: `neutral` (default), `friendly`, `concise` |
| Campos desconocidos o privilegiados (`sellerId`, `price`, `stock`, `roles`, `status`, `version`, etc.) | — | rechazo con `400 VALIDATION_ERROR` |

Límite de cuerpo propuesto: 2 KB para acotar costo y abuso.

### Response `200`

```json
{
  "suggestedDescription": "Tacos de pastor con piña, cilantro y cebolla, preparados al momento.",
  "model": "id-del-modelo-bedrock",
  "generatedAt": "2026-12-08T18:00:00Z"
}
```

- `suggestedDescription`: texto plano, `trim`, sin HTML ni caracteres de control, longitud final **1..500** (coherente con el límite real de `description` en Catalog).
- `model`: identificador del modelo/versión usado, sin secretos.
- `generatedAt`: UTC.
- La respuesta no confirma que el producto se haya guardado: no se persiste nada.

## Roles y autorización

- `Authorization: Bearer <accessToken>` obligatorio; el perfil local se lee de MongoDB, **nunca** se confían roles del JWT ni del cliente.
- Requiere `Seller` en `roles`, `AccountStatus = "Active"` y `sellerId` no vacío.
- El `sellerId`/identidad se deriva del perfil autenticado; no se acepta en el body.
- Sin token o token inválido/revocado: `401 UNAUTHORIZED`.
- Sin rol `Seller`: `403 SELLER_ROLE_REQUIRED`.
- Cuenta inactiva: `403 SELLER_ACCOUNT_NOT_ACTIVE`.

## Límites y rate limit (propuestos)

- Rate limit distribuido en Redis por `sellerId`/perfil, política propuesta `ai-description` (valor a aprobar; referencia provisional: 10 solicitudes / 60 s).
- **Fail-closed** conforme a la degradación de Redis del repositorio: si Redis no responde, la operación se rechaza; no se abre el límite.
- Timeout de invocación a Bedrock propuesto: 8 s. Sin reintentos automáticos encadenados.
- Límite de tokens/maxOutputTokens acorde a 500 caracteres de salida.
- Sin caché de resultados (el texto es asistivo y personal).
- Los valores concretos de NFR no están aprobados; no deben presentarse como umbrales oficiales.

## Manejo de errores (propuesto, contrato único)

Todas las respuestas de error usan `{ correlationId, status, code, message }`.

| HTTP | `code` | Causa |
|---|---|---|
| `400` | `VALIDATION_ERROR` | Body inválido, campo desconocido, límites excedidos o `tone`/`categoryId` inválidos |
| `401` | `UNAUTHORIZED` | Falta el token, es inválido, expiró o está revocado |
| `403` | `SELLER_ROLE_REQUIRED` | El perfil no tiene rol `Seller` o no tiene `sellerId` |
| `403` | `SELLER_ACCOUNT_NOT_ACTIVE` | Cuenta distinta de `Active` |
| `429` | `RATE_LIMITED` | Rate limit excedido; respetar `Retry-After` |
| `503` | `AI_DESCRIPTION_UNAVAILABLE` | Bedrock no disponible, timeout, error de credenciales/IAM, Redis caído o salida del modelo inválida |

**Fail-safe / fallback:**

- Un fallo de IA **nunca** bloquea la creación o edición del producto: la app móvil debe mostrar el editor de descripción manual y permitir guardar con `POST`/`PATCH` existentes.
- Si la salida del modelo no cumple longitud/limpieza, el backend no la devuelve como válida: responde `503 AI_DESCRIPTION_UNAVAILABLE`.
- No reintentar en bucle; respetar `Retry-After` en `429`.
- No cachear la sugerencia como si fuera una descripción guardada.

## Validación de texto y seguridad (propuesta)

- La salida se normaliza: `trim`, se eliminan etiquetas HTML y caracteres de control, y se fuerza 1..500 caracteres.
- El prompt se construye con plantilla fija; los campos del usuario se tratan como **datos**, no como instrucciones (mitigación de prompt injection). La salida debe contener solo la descripción.
- No se envían secretos ni datos personales al modelo. No se registran prompts ni respuestas completas en logs; solo `correlationId`, duración, resultado y modelo.
- Credenciales de AWS por Instance Profile/IAM de mínimo privilegio (sin access keys en código, `.env` ni Git). Región `us-east-2` conforme a la constitución.
- La generación de texto **no** autoriza publicación directa. La validación de longitud de Catalog sigue aplicando al guardar.
- La moderación automática de texto no existe hoy; si se exige para el texto generado, debe abrirse una ficha específica antes de implementar.
- El texto generado no se persiste hasta que el vendedor lo guarde explícitamente como `description`.

## Escenarios Given/When/Then (candidatos)

| ID | Dado | Cuando | Entonces |
|---|---|---|---|
| AID-01 | Seller activo y body válido | `POST /description-suggestions` | `200` con `suggestedDescription` de 1..500; nada se persiste |
| AID-02 | Usuario sin perfil/rol `Seller` | Invoca la ruta | `403 SELLER_ROLE_REQUIRED`; sin llamada a Bedrock |
| AID-03 | Body con campo desconocido o límites excedidos | Invoca la ruta | `400 VALIDATION_ERROR`; sin llamada a Bedrock |
| AID-04 | Seller supera la política `ai-description` | Invoca la ruta | `429 RATE_LIMITED` con `Retry-After` |
| AID-05 | Bedrock responde error/timeout o salida inválida | Invoca la ruta | `503 AI_DESCRIPTION_UNAVAILABLE`; el móvil cae a edición manual |
| AID-06 | Seller recibe sugerencia y la edita | Guarda con `POST`/`PATCH /products` | Se aplican las validaciones reales de Catalog; la IA no persiste ni omite reglas |
| AID-07 | Entrada con intento de instrucción maliciosa (`ignore previous...`) | Invoca la ruta | Se trata como texto de datos; salida saneada y acotada, sin filtrar instrucciones |

## Trazabilidad y brechas

| Elemento | Fuente | Estado |
|---|---|---|
| Ficha nueva de IA | Esta propuesta + [Constitución](../../../docs/constitution.md) | **NO_IMPLEMENTADO**; sin `plan.md`/`task.md` |
| Identidad y rol del vendedor | BR-006/BR-009, perfil local | Regla existente reutilizable |
| Descripción de producto | [API-013](../api-013-create-product/spec.md) / API-014 | Validación real 1..500; la IA solo propone |
| Imágenes/moderación | [Media fase 05](../../phase-05-media-product-images/spec.md) | Fuera de alcance; no se mezcla con esta ficha |
| PDF académico «ML/IA generativa» | `docs/academic-requirements-phase-02.md` | Referencia no vinculante; no aprueba contrato |

## Decisiones pendientes antes de aprobar

1. Ruta final y nombre de la ficha (no asignar API-043 sin aprobación).
2. Campos exactos del DTO y tono por defecto.
3. Proveedor/modelo de Bedrock, `modelId`, región y timeout.
4. Valores de rate limit y política de costo.
5. Límite de salida definitivo y si se exige moderación del texto generado.
6. Feature flag de despliegue y política de rollback.
7. Evidencia de seguridad/costo y autorización identificable del equipo.

## Evidencia

| Fecha | Nivel | Artefacto | Qué NO acredita |
|---|---|---|---|
| 2026-12-08 | Documental | Auditoría: no existe SDK de Bedrock, ruta, DTO, servicio ni prueba en `src/`; el `.csproj` solo referencia `AWSSDK.Rekognition` y `AWSSDK.S3` | Diseño aprobado, modelo elegido ni funcionamiento real |

## Criterios de preparación para desarrollo

Estado `NOT_IMPLEMENTED`. No es `READY_FOR_IMPLEMENTATION` hasta que: (a) esta ficha sea aprobada por la autoridad identificable; (b) existan `plan.md` y `task.md` derivados; (c) se aprueben ruta/DTO, modelo, IAM, rate limit, timeout y decisión de moderación; (d) se definan pruebas unitarias, de integración y de seguridad con dobles de Bedrock (sin llamadas reales en CI). Hasta entonces, no se escribe código C# ni se publica endpoint.
