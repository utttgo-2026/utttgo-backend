# Tareas — Recuperación de contraseña

Ficha: [spec.md](spec.md). Estado: APROBADA por autorización explícita del propietario (2026-12-10).

- [x] Diagnóstico y estrategia confirmada (ver spec.md, "Alcance" y "Seguridad").
- [x] `PasswordRecoveryService`, contratos `ForgotPasswordRequest` y `ResetPasswordRequest`.
- [x] `SupabasePasswordRecoveryClient` (recover y user) con `PasswordRecoveryOptions`.
- [x] `RedisPasswordRecoveryRateLimitGate` y políticas `AuthRecoveryIp` / `AuthRecoveryEmail`.
- [x] `PasswordRecoveryController` con `forgot-password` y `reset-password`.
- [x] Validadores `ForgotPasswordRequestValidator` y `ResetPasswordRequestValidator`.
- [x] `SUPABASE_PASSWORD_RESET_REDIRECT_URL` en `.env.example` (vacía por defecto).
- [x] Registro en `Program.cs` (solo líneas añadidas).
- [x] Pruebas unitarias (34 de recuperación; 538/538 en la suite completa).
- [x] Pruebas de integración de endpoints con dobles (20) y de seguridad (6).
- [ ] Prueba de rate limit con Redis real (`PasswordRecoveryRateLimitTests`): escrita; requiere Docker, no ejecutada aquí.
- [x] Snapshot OpenAPI regenerado y verificado: 95 adiciones, 0 eliminaciones.
- [x] Documentación: guía móvil §11, PROJECT_STATUS.md, memoria.md.
- [ ] Prueba contra Supabase real (proyecto de staging, correo real): pendiente de propietario.
- [ ] Deep link del correo en la app móvil: fuera de alcance (guía §11).
- [ ] Confirmar decisiones abiertas de spec.md.
