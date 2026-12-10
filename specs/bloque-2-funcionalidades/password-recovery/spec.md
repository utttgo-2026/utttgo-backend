# Recuperación de contraseña por correo — Identity (BR-013)

Estado de aprobación: **APROBADA por autorización explícita del propietario el 2026-12-10**. La aprobación se concedió para esta entrega con plazo de horas; no pasó la revisión formal del equipo. Revisar y confirmar antes de considerarla cerrada.

Referencias: BR-013 (recuperación por enlace al correo registrado, usando Supabase Auth), AGENTS.md §3.3 (fail-closed), §6.1 (degradación de Redis), §5.1 (contrato de error único con `correlationId`).

## Alcance

Dos rutas nuevas, sin cambios en login, register, logout, refresh, me ni en sus DTOs:

| Método | Ruta | Acceso |
|---|---|---|
| POST | `/api/v1/auth/forgot-password` | Público |
| POST | `/api/v1/auth/reset-password` | Público (requiere el access token que Supabase entrega al abrir el enlace) |

## Contrato: `POST /api/v1/auth/forgot-password`

Body: `{ "email": "alumno@uttt.edu.mx" }`. Campos desconocidos → `400`. El correo se normaliza (recortado y en minúsculas).

| Estado | Cuándo | Cuerpo |
|---|---|---|
| `200` | Cualquier correo válido que pase el rate limit, exista o no la cuenta | `{ "message": "Si el correo está registrado, recibirás instrucciones para restablecer tu contraseña." }` |
| `400 VALIDATION_ERROR` | Correo vacío o con formato inválido, o campos extra | Error único con `correlationId` |
| `413 REQUEST_TOO_LARGE` | Body mayor de 8 KB (filtro existente `RegistrationRequestSizeFilter`) | Error único |
| `429 RATE_LIMITED` | Límite por IP o por correo excedido | Error único |
| `503 AUTH_UNAVAILABLE` | Redis, Supabase o configuración no disponibles (fail-closed) | Error único |

**Anti-enumeración:** la respuesta `200` es idéntica para cuentas registradas y no registradas, en cuerpo, código y cabeceras. El servicio no ramifica según la respuesta de Supabase: cualquier respuesta no-5xx de `POST /auth/v1/recover` (incluidos correo desconocido, límite de envío `over_email_send_rate_limit` y rechazos 4xx) se responde igual; solo se registra el código HTTP. Un `429` o `503` del propio backend no depende de que la cuenta exista, así que no revela nada sobre ella.

Límites conocidos de este diseño: el tiempo de respuesta puede diferir entre cuentas existentes y no existentes, porque Supabase envía correo solo a las primeras. No se mitiga en esta ficha.

## Contrato: `POST /api/v1/auth/reset-password`

Body: `{ "accessToken": "<token que Supabase entrega al abrir el enlace>", "newPassword": "..." }`. Campos desconocidos → `400`.

| Estado | Cuándo | Cuerpo |
|---|---|---|
| `200` | Supabase actualizó la contraseña | `{ "message": "Contraseña actualizada. Inicia sesión de nuevo." }`. No devuelve sesión |
| `400 VALIDATION_ERROR` | `accessToken` vacío o demasiado largo, `newPassword` vacía o solo espacios, campos extra, o rechazo genérico de Supabase (por ejemplo, misma contraseña) | Error único |
| `400 WEAK_PASSWORD` | Supabase rechaza la contraseña por débil (`weak_password`) | Error único |
| `401 INVALID_RESET_TOKEN` | Token inválido, expirado o sin sesión en Supabase (`401`/`403` del proveedor) | Error único |
| `413 REQUEST_TOO_LARGE` | Body mayor de 8 KB | Error único |
| `429 RATE_LIMITED` | Límite por IP excedido | Error único |
| `503 AUTH_UNAVAILABLE` | Redis o Supabase no disponibles (5xx, transporte, timeout) | Error único |

**Reglas de contraseña:** el registro solo exige contraseña no vacía (`RegisterRequestValidator`); la complejidad la aplica Supabase Auth y llega como `weak_password`. Este endpoint sigue la misma regla: el backend no añade reglas locales de complejidad. Si el producto quiere reglas propias, debe decidirse para registro y recuperación a la vez.

**Sesiones previas:** tras una actualización exitosa, el backend llama al logout global de Supabase con el mismo access token (`ISupabaseSessionRevoker.RevokeGloballyAsync`, adaptador existente). Es *best-effort*: un fallo se registra y no deshace el cambio de contraseña. Como los refresh tokens móviles se renuevan contra Supabase, las sesiones que dependían de la cuenta dejan de renovarse. No se toca la familia local de Redis directamente. La revocación del `jti` del token de recuperación en la blacklist de Redis **no** se hace.

## Configuración

| Variable | Obligatoria | Valor por defecto seguro | Uso |
|---|---|---|---|
| `SUPABASE_URL`, `SUPABASE_ANON_KEY` | Sí (ya existentes) | — | Sin ellas, ambos endpoints responden `503` |
| `SUPABASE_PASSWORD_RESET_REDIRECT_URL` | No | vacía: Supabase usa su Site URL | Se envía como `redirect_to` solo si es un URI absoluto sin fragmento. Debe estar en la lista de URLs permitidas de Supabase. Si es inválida, se omite y se registra un aviso |

Rate limit (`appsettings.json` → `RateLimiting`, políticas nuevas): `AuthRecoveryIp` 10 peticiones / 900 s; `AuthRecoveryEmail` 3 / 900 s. `forgot-password` aplica IP y correo; `reset-password` aplica IP. Redis es fail-closed: un error del limitador responde `503`.

## Seguridad

- Ninguna clave de Supabase se escribe en código, appsettings ni Git. `.env.example` solo añade la variable vacía.
- Logs: solo código HTTP y código de error seguro de Supabase. No se registran correo, token, contraseña ni cuerpo.
- Errores sin eco de entrada: ninguna respuesta incluye el correo, el token ni la contraseña.
- Orden de validación: el proveedor no se llama si el rate limit o la validación fallan.

## Fuera de alcance

- Implementar el deep link del correo: se documenta en `docs/guia-integracion-movil.md` §11, sin código.
- Pantallas o flujo de correo en Supabase (plantillas de correo).
- Reglas locales de complejidad de contraseña.
- Blacklist Redis del `jti` de recuperación.
- Adaptador `LocalStaging`: estos endpoints no tienen doble en ese perfil; sin configuración de Supabase responden `503`.

## Criterios verificables (Given/When/Then)

1. **Dado** un correo registrado o no registrado, **cuando** llega `forgot-password` válido, **entonces** `200` con el mensaje genérico y el mismo cuerpo. *Pruebas:* `PasswordRecoveryEndpointTests.ForgotPasswordAnswersIdenticallyForRegisteredAndUnknownAddresses`, `PasswordRecoverySecurityTests.ForgotResponseIsIdenticalForExistingAndMissingAccounts`.
2. **Dado** un correo con mayúsculas o espacios, **cuando** se pide recuperación, **entonces** Supabase recibe el correo normalizado. *Prueba:* `ForgotPasswordHandsNormalizedEmailToProviderOnly`.
3. **Dado** un límite excedido, **cuando** se pide recuperación, **entonces** `429` sin llamar a Supabase. *Pruebas:* `PasswordRecoveryServiceTests.RateLimitedRequestNeverCallsSupabase`, `ForgotPasswordRateLimitDenialReturns429WithoutProviderCall`, `ForgotRateLimitBlocksBeforeProviderAndLeaksNoAddress`.
4. **Dado** un fallo del limitador o de Supabase, **cuando** se pide recuperación, **entonces** `503` (fail-closed) y nunca `200`. *Pruebas:* `RateLimitFaultFailsClosed`, `ProviderFaultIsUnavailableAndNeverAccepted`, `ForgotPasswordProviderOutageReturnsSanitized503`.
5. **Dado** un token válido y una contraseña aceptable, **cuando** se llama a `reset-password`, **entonces** `200`, sin sesión en la respuesta, y se pide logout global. *Pruebas:* `SuccessfulResetRevokesSessionsGlobally`, `UpdateSendsBearerAndPasswordToUserEndpoint`, `ResetPasswordUpdatedReturns200WithoutSession`.
6. **Dado** un token inválido o expirado, **cuando** se llama a `reset-password`, **entonces** `401 INVALID_RESET_TOKEN` y no se revocan sesiones. *Pruebas:* `FailedResetDoesNotRevokeSessions`, `UpdateMapsProviderRefusalsWithoutLeakingDetails`, `ResetPasswordMapsOutcomesToContract`.
7. **Dado** una contraseña débil según Supabase, **cuando** se llama a `reset-password`, **entonces** `400 WEAK_PASSWORD`. *Pruebas:* `UpdateMapsProviderRefusalsWithoutLeakingDetails` (caso `weak_password`), `ResetPasswordMapsOutcomesToContract`.
8. **Dado** cualquier error, **cuando** se responde, **entonces** no aparecen correo, token ni contraseña, y el cuerpo incluye `correlationId`. *Pruebas:* `ResetErrorsNeverEchoTokenOrPassword`, `LogsContainOnlyStatusAndSafeCodeNeverTokensOrPasswords`.
9. **Dado** un límite de Redis por correo (3 / 900 s), **cuando** se superan intentos del mismo correo, **entonces** se bloquea solo ese correo. *Prueba:* `PasswordRecoveryRateLimitTests` (Docker; no ejecutada en este entorno).
10. **Dado** `SUPABASE_PASSWORD_RESET_REDIRECT_URL` vacía o inválida, **cuando** se pide recuperación, **entonces** no se envía `redirect_to` y el arranque no falla. *Pruebas:* `RecoverPostsOnlyEmailToConfiguredEndpointWithoutRedirectByDefault`, `InvalidConfiguredRedirectIsOmittedInsteadOfSent`.

## Decisiones abiertas

- Confirmar si el logout global tras reset es el comportamiento deseado (por defecto sí).
- Confirmar si el producto necesita reglas de complejidad locales (hoy solo Supabase).
- Deep link del correo para la app móvil (ver guía §11).
