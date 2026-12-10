# Plan — Recuperación de contraseña

Ficha: [spec.md](spec.md). Estado: APROBADA por autorización explícita del propietario (2026-12-10).

## Estrategia

- Código nuevo y aditivo en `Modules/Identity` (Application, Contracts, Validators, Controllers, Infrastructure), sin editar login, register, logout, refresh, me ni `SupabaseAuthClient`.
- Cliente Supabase propio (`SupabasePasswordRecoveryClient`) para `recover` y `user`; no reutiliza `SupabaseAuthClient` porque su `Endpoint` es privado.
- Rate limit con dos políticas nuevas en `RateLimitingOptions` (`AuthRecoveryIp`, `AuthRecoveryEmail`). Las políticas faltantes lanzan excepción, así que van en `appsettings.json`.
- Reutiliza sin cambios el filtro de tamaño `RegistrationRequestSizeFilter`, el `ISupabaseSessionRevoker` y `EmailNormalizer`.
- Program.cs: solo se añaden 8 líneas de registro. El orden del middleware no cambia.
- Snapshot OpenAPI regenerado con `UTTTGO_WRITE_OPENAPI_SNAPSHOT=1`: 95 líneas añadidas, 0 eliminadas.

## Pasos

1. Diagnóstico: SupabaseAuthClient, configuración, ApiError, RedisRateLimiter.
2. Servicio y contratos de aplicación.
3. Cliente Supabase y gate Redis.
4. Controlador y validadores.
5. Configuración: políticas de rate limit, `.env.example`, registro en Program.cs.
6. Pruebas unitarias, integración y seguridad con dobles; una prueba de rate limit con Testcontainers.
7. Documentación y snapshot OpenAPI.
