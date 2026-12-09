# Moderación automática de texto (Amazon Bedrock Guardrails) · spec

Estado de aprobación de la ficha: **APROBADA** por el propietario (2026-12-09).
Estado operativo: **desplegado y activo en producción** desde el PR #103 (commit `023efad`, 2026-12-09). Guardrail `7crt5ebh3bds`, versión publicada `1`, en `us-east-2`.

## Autoridad y alcance

- Aplica moderación previa a texto escrito por vendedores y a la sugerencia de Nova Lite, antes de guardar o devolver.
- No añade rutas nuevas. Cambia contratos de rutas existentes (ver § Contratos): añade códigos `422 CONTENT_MODERATION_REJECTED` y `503 TEXT_MODERATION_UNAVAILABLE`. Por eso la ficha queda en borrador hasta aprobación.
- No modifica Nova Lite, Amazon Rekognition, FCM, la bandeja de notificaciones ni el orden del middleware.

## Campos evaluados

Los nombres son los **campos públicos del JSON** que envía el cliente.

| Endpoint | Campos moderados | Cuándo |
|---|---|---|
| `POST /api/v1/products` | `name`, `description`, `ingredients[i]` | Antes de tocar imágenes o persistir |
| `PATCH /api/v1/products/{productId}` | Solo los presentes en el PATCH: `name`, `description`, `ingredients[i]` | Después de comprobar propiedad, antes de persistir |
| `POST /api/v1/products/generate-description` | Entrada: `name`, `ingredients[i]`. Salida: `generatedDescription` | Entrada antes de Nova Lite; salida antes de devolver |
| `POST /api/v1/sellers/activation-requests` | `storeName`, `description` | Antes de crear el perfil |
| `PATCH /api/v1/sellers/me` | Solo los presentes: `storeName`, `description` | Después de comprobar rol y estado, antes de persistir |

`phone` no se modera: es un dato de contacto, no texto libre. `ingredients[i]` usa el índice del arreglo enviado por el cliente.

## Flujo de moderación

1. Por cada campo con texto no vacío se evalúan dos variantes: el texto original y una variante normalizada en C# (`TextModerationNormalizer`).
2. La normalización quita acentos y diéresis, sustituye leetspeak (`0→o`, `1→i`, `3→e`, `4→a`, `5→s`, `7→t`, `@→a`, `$→s`, `8→b`) y elimina separadores entre letras (`p.e.n.d.e.j.o`).
3. Cada variante se envía a `ApplyGuardrail` (`INPUT`, o `OUTPUT` para la sugerencia). Si el guardrail interviene, el campo queda rechazado.
4. El texto **almacenado nunca se altera**: la normalización solo amplía la detección.
5. Si cualquier llamada falla o supera el timeout (`BEDROCK_GUARDRAIL_TIMEOUT_SECONDS`, 5 s por defecto), el resultado es **indisponible** y la operación se detiene (fail-closed).
6. Se reportan todos los campos rechazados, no solo el primero.

## Configuración

| Variable | Valor por defecto | Nota |
|---|---|---|
| `BEDROCK_GUARDRAIL_ID` | vacío | Vacío = indisponible (fail-closed, `503`) |
| `BEDROCK_GUARDRAIL_VERSION` | `DRAFT` | En producción debe fijarse una versión publicada |
| `BEDROCK_GUARDRAIL_TIMEOUT_SECONDS` | `5` | Rango 1–30 |

Credenciales: instance profile de la EC2. Ninguna clave en código ni en configuración.

## Infraestructura (Terraform, aplicada)

Aplicada el 2026-12-09 con `terraform apply` acotado (`-target`) a los recursos del guardrail y su permiso IAM. Verificado: `BEDROCK_GUARDRAIL_ID` y `BEDROCK_GUARDRAIL_VERSION` están en el entorno de ambas réplicas de la API.

- `aws_bedrock_guardrail.text_moderation` en `us-east-2`: filtros de contenido `HATE` (HIGH), `INSULTS` (MEDIUM), `SEXUAL` (HIGH), `VIOLENCE` (MEDIUM); lista administrada `PROFANITY`; palabras en español de México (`pendejo`, `chingar`, `culero`, `cabron`, `puta`, `mierda`, `verga`, `marica`, `pinche`, entre otras); mensajes de bloqueo en español.
- `aws_bedrock_guardrail_version.text_moderation`.
- IAM: `bedrock:ApplyGuardrail` sobre el **ARN exacto** del guardrail (`aws_bedrock_guardrail.text_moderation.guardrail_arn`). Se usa el ARN exacto en lugar de `guardrail/*`, más restrictivo.
- Ningún término de comida legítima figura en la lista: pollo, huevos, chile, chorizo, tacos de lengua.

## Contratos

### `422 CONTENT_MODERATION_REJECTED`

Aplica a los endpoints de la tabla. Cuerpo: envelope `ApiError` más `rejectedFields`.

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

`rejectedFields` siempre está presente en los `422` de estos endpoints. Vale `[]` cuando el `422` no es un rechazo de texto (por ejemplo, `IMAGE_NOT_APPROVED`, que conserva su `code` original).

### `503 TEXT_MODERATION_UNAVAILABLE`

```json
{
  "correlationId": "req-…",
  "status": 503,
  "code": "TEXT_MODERATION_UNAVAILABLE",
  "message": "No pudimos revisar el contenido en este momento. Intenta de nuevo en unos minutos."
}
```

La operación no se realizó. El cliente debe conservar el formulario y reintentar.

### Mensajes por campo

`name`, `description`, `storeName`, `ingredients[i]` y `generatedDescription` tienen mensajes en español fijos en `RejectionMessages`.

## Pruebas

| Caso | Tipo | Archivo |
|---|---|---|
| Normalización de leetspeak, separadores y acentos | Unitaria | `tests/UtttGo.UnitTests/TextModerationTests.cs` |
| Comida mexicana legítima: sin variante extra que bloquear | Unitaria | `TextModerationTests.cs` |
| Campo exacto e índice de ingrediente; todos los campos rechazados | Unitaria | `TextModerationTests.cs` |
| Guardrail inalcanzable → indisponible | Unitaria | `TextModerationTests.cs` |
| Salida `OUTPUT` mapea `generatedDescription` | Unitaria | `TextModerationTests.cs` |
| Servicios de producto, generación, perfil y activación con moderación aprobada | Unitaria | `CatalogWriteServiceTests.cs`, `ProductDescriptionServiceTests.cs`, `SellerActivationServiceTests.cs`, `UpdateOwnSellerProfileServiceTests.cs` |
| `POST /api/v1/products`: `422` con campo `name`, `ingredients[1]`, sin persistir | Integración | `tests/UtttGo.IntegrationTests/ContentModerationEndpointTests.cs` |
| `POST /api/v1/products`: `503` sin persistir | Integración | `ContentModerationEndpointTests.cs` |
| Tacos de lengua, pollo, huevos, chile y chorizo se publican (`201`) | Integración | `ContentModerationEndpointTests.cs` |
| Contrato OpenAPI: `422` apunta a `ContentModerationError` | Integración | `tests/UtttGo.IntegrationTests/OpenApiContractTests.cs` |

Las pruebas usan un guardrail de **doble** (`GuardrailStub`). **No prueban el comportamiento real de Amazon Bedrock Guardrails**: los filtros, la lista de palabras y los falsos positivos reales solo se verifican tras crear el guardrail y ejecutar una llamada `ApplyGuardrail` con credenciales de la cuenta.


### Verificación en vivo en producción (2026-12-09)

Ejecutada con una cuenta de vendedor del propietario contra `POST /api/v1/products/generate-description`. Ese endpoint no persiste nada, así que no hubo datos que limpiar.

| Caso | Entrada | Resultado observado |
|---|---|---|
| Aprobado (comida legítima) | `name: "Tacos de lengua"`, `ingredients: ["Pollo","Huevos","Chile","Chorizo"]` | `200`, `suggestedDescription` generada, `model: us.amazon.nova-lite-v1:0` |
| Rechazado (leetspeak en ingrediente) | `ingredients: ["Queso","p3nd3j0"]` | `422`, `code: CONTENT_MODERATION_REJECTED`, `rejectedFields: [{"field":"ingredients[1]"}]` |
| Rechazado (separadores en nombre) | `name: "P.E.N.D.E.J.O"` | `422`, `code: CONTENT_MODERATION_REJECTED`, `rejectedFields: [{"field":"name"}]` |

No se observó el `503 TEXT_MODERATION_UNAVAILABLE` en producción: solo se produce si el guardrail no responde, y no se provocó ese fallo. Su contrato se verifica con pruebas de integración.

## Preguntas abiertas para el propietario

1. Aprobación de la ficha y de los cambios de contrato: resuelta.
2. ¿Revisar la lista de palabras y los niveles de filtro antes de `terraform apply`?
3. ¿Qué versión publicada del guardrail fijar en producción tras el primer apply?
4. Mientras `BEDROCK_GUARDRAIL_ID` esté vacío, la publicación de productos y perfiles devuelve `503`. ¿Aceptar ese bloqueo temporal en producción?
