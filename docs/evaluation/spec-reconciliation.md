# Conciliación SDD y estado real

## Corte

2026-12-02. La autoridad es `docs/constitution.md`, seguida por cada ficha
`spec.md`, `plan.md` y `task.md`. El Excel de 42 rutas permanece sin cambios.

## Resultado

| Área | Estado real | Estado documental |
|---|---|---|
| Media upload | Implementada localmente con Mongo, Redis, S3 emulado y moderador doble | API-017 sigue ficha inventariada; límites y evidencia externa separados |
| Media confirm | Ruta implementada, compatible con API-018 | Ficha adicional funcional comunicada; no es API-043 |
| Media GET | Ruta implementada para propietario y `Approved` | Ficha adicional funcional comunicada; no es API-044 |
| DELETE producto | No existe ruta | Propuesta bloqueada, sin autorización de código |
| Refresh/reset | Delegados a Supabase SDK | DEC-024; no se crea endpoint backend |
| Versionamiento | SemVer, DEP, GHCR y SSM documentados | Gate colectivo y aprobación operativa aún abiertos |

## Evidencia y límites

Las suites locales y LocalStack prueban comportamiento candidato, no IAM,
privacidad real de S3, Rekognition real, FCM real ni despliegue productivo de
cada flujo. `GET /health` prueba readiness, no contratos funcionales.

## Drift corregido

Se debe leer como histórico cualquier texto que diga que Media no existe, que el
catálogo no tiene productos o que no existe logout. La eliminación puntual de
producto continúa sin ruta aprobada. Las referencias a refresh/reset se entienden
como operaciones de Supabase, no como endpoints backend.
