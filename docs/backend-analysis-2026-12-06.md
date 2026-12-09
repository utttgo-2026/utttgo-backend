# Análisis backend UTTT-GO — 2026-12-06

> Corte posterior al cierre de huecos de pruebas de seguridad. Las cifras de
> pruebas son las verificadas localmente en Release: **439 unitarias, 351 de
> integración y 230 de seguridad** (1020 en total). El indicador técnico/operativo
> de seguridad estimado es **92/100** para el entorno productivo HTTPS; no es una
> certificación formal ni equivale a cumplimiento normativo externo.

| # | Tema | Respuesta | Evidencia |
|---|---|---|---|
| 1 | Framework / arquitectura | **ASP.NET Core 10 (C# 14)**, monolito modular por fronteras (`Modules/*`), API REST stateless | `src/UTTTGO.Api/Program.cs`, `README.md` |
| 2 | Cloud / región | **AWS `us-east-2`** (Ohio), Free Tier | `infra/terraform/*.tf`, `docs/constitution.md` |
| 3 | Servicios AWS | EC2 + EIP, S3 privado, Rekognition, Bedrock, CloudWatch Logs/alarmas, IAM/SSM, AWS Budget, SNS | `infra/terraform/main.tf`, `monitoring.tf`, `product-description-ai` |
| 4 | Servicios externos a AWS | **Supabase Auth**, **MongoDB Atlas**, **Firebase FCM**, **GitHub Container Registry** | `Program.cs`, `appsettings.json`, `.github/workflows/cd-deploy.yml` |
| 5 | Cómputo | **1 EC2 t3.micro** (Ubuntu 24.04) + Elastic IP `3.129.142.54` | `infra/terraform/main.tf` |
| 6 | Despliegue | **2 réplicas Docker Compose** de la API + Redis contenedor | `docker-compose.yml`, `docker-compose.prod.yml` |
| 7 | Balanceo de carga | **Nginx** (software LB, `proxy_pass http://api:8080`) | `nginx/nginx.conf`, `nginx/conf.d/` |
| 8 | IaC | **Terraform** (provider `~>6.0`); estado local fuera de Git, backend remoto S3 + DynamoDB pendiente antes de producción | `infra/terraform/`, `bootstrap/` |
| 9 | Observabilidad | CloudWatch Logs (driver `awslogs`, grupo `/utttgo/api/dev`), alarmas CPU>80 % y StatusCheckFailed → SNS email, Serilog JSON; sin CloudWatch Agent (no métricas de memoria/disco) | `monitoring.tf`, `docker-compose.prod.yml` |
| 10 | TLS | Let's Encrypt/Certbot, `3.129.142.54.nip.io`, TLSv1.2/1.3, HSTS, HTTP→301, fail-closed | `docs/tls-fail-closed.md`, `nginx/conf.d/tls.conf.template` |
| 11 | CI (herramientas) | NuGetAudit, `dotnet format`, build Release, unit/integration/security, **Gitleaks**, **Semgrep**, **Stryker**, **Dockle**, **Trivy**, **CycloneDX SBOM**, **ZAP (DAST)**, **Schemathesis (fuzz)**, **Terraform fmt/validate**, quality-gate | `.github/workflows/ci-1.yml` |
| 12 | CD | `workflow_run` de CI-1 en `main` → **AWS SSM `send-command`** (`infra/ssm/deploy.sh`), imagen GHCR SHA/SemVer, **Cosign keyless**, SBOM | `.github/workflows/cd-deploy.yml` |
| 13 | % seguridad (DevSecOps) | **92/100 como indicador técnico/operativo estimado en producción** sobre `https://3.129.142.54.nip.io`. La postura se respalda en JWT validado, Redis para revocación (`revoked:{jti}`) y rate limiting fail-closed, autorización por propietario, FluentValidation, CORS explícito, headers de seguridad, HTTPS/HSTS, S3 privado con URLs presignadas, Rekognition, Gitleaks, Semgrep, OWASP ZAP, Trivy, Dockle, CycloneDX SBOM, Stryker y validación Terraform. No equivale a certificación formal ni cumplimiento normativo externo. | `ci-1.yml`, Terraform, `docs/evaluation/owasp-top10-mapping.md`, `PROJECT_STATUS.md` |
| 14 | Nivel bancario/fintech | **No**. MVP académico con controles DevSecOps sólidos; sin WAF/Shield, sin HA multi-AZ ni auditoría formal | — |
| 15 | Vulnerabilidades críticas | **Ninguna documentada**; los gates bloquean HIGH/CRITICAL (Trivy, Dockle ERROR, Semgrep ERROR, ZAP High/Critical, NuGetAudit, Schemathesis 5xx). Riesgos residuales: claves AWS estáticas de fallback en CD, sin WAF/Shield, EC2 única (SPOF), sin CloudWatch Agent y Gitleaks en commits no bloqueante | `ci-1.yml`, `cd-deploy.yml` |
| 16 | N.º endpoints | **50 funcionales** + `/health` + `/openapi/v1.json` + `/openapi` = **53** | 50 atributos `[Http*]` en `Modules/**/Controllers` |
| 17 | Lista endpoints | auth: register/login/me/refresh/logout; users: me GET/PATCH/DELETE y estado de baja; sellers: activation-requests, me GET/PATCH, `{id}`, me/products, me/orders; categories; products: list/detail/create/patch/availability; admin/categories CRUD; orders: create/mine/detail/cancel/status/delivery-token/delivery-confirmations; reviews: create/list y moderación admin; favorites; notifications + device-tokens; chat messages; admin users/status/reports; media upload-url/complete/confirm/get | `Modules/**/Controllers/*.cs` |
| 18 | Specs SDD | Fichas atómicas **API-001..042** (API-016 retirada por DEC-019) + `bloque-1`, `bloque-2`, `phase-02..07`, `cross-cutting` | `specs/**/spec.md` |
| 19 | Cobertura de tests por endpoint | Integración **50/50**; seguridad directa **50/50** (tras añadir categorías Admin, `GET /sellers/me/orders` y refresh); unitarias a nivel servicio en todos los módulos | `tests/UtttGo.*` |
| 20 | Tipos de prueba | Unitarias (xUnit/FluentAssertions/Moq), integración (`WebApplicationFactory` + Testcontainers MongoDB 7/Redis 7), seguridad, E2E (`EndToEnd/`), contrato OpenAPI, mutation (Stryker), fuzz (Schemathesis), DAST (ZAP) | `tests/`, `ci-1.yml` |
| 21 | Cantidad de pruebas | **439 unitarias + 351 integración + 230 seguridad = 1020** | verificación Release 2026-12-06 |
| 22 | Base de datos | **MongoDB Atlas** (NoSQL documental) + **Redis** (KV en memoria) | `appsettings.json`, `persistencia-mongodb` |
| 23 | Uso de caché | Redis: catálogo/categorías (`ICatalogCache`), rate limit, revocación JWT y reservas de refresh | `Redis/*`, `appsettings.json` |
| 24 | Optimización de rendimiento DB | Índices compuestos/únicos, TTL `createdAt_ttl_3d`, proyecciones, paginación, caché Redis, compresión de respuestas y límites Kestrel/Nginx (1 MiB/32 KiB/8 KiB) | specs, `Program.cs`, `docs/response-compression.md` |
| 25 | Features transversales | caching, rate limiting, middleware pipeline, paginación, indexación, `System.Text.Json` y compresión | `Program.cs`, `appsettings.json` |
| 26 | Logout | **Sí**, `POST /api/v1/auth/logout` (API-003): revoca en Redis (`revoked:{jti}` hasta `exp`) y cierra la sesión local de Supabase | `LogoutService`, `docs/traceability.md` |
| 27 | MCP | **Se utilizaron herramientas MCP/integraciones de apoyo en el entorno de trabajo y flujo operativo**, junto con AWS CLI y Terraform, durante el desarrollo y la verificación en AWS. No existen servidores MCP embebidos en la aplicación ni archivos de configuración MCP fijos en el repositorio. | `PROJECT_STATUS.md`, `memoria.md`, `docs/academic-requirements-phase-02.md` |
| 28 | Versionamiento | API `/api/v1`; imágenes Docker por SHA/SemVer inmutables; snapshots de contrato OpenAPI | `Program.cs`, `cd-deploy.yml`, `OpenApiContractTests` |
| 29 | CDN | **No se usa CDN.** Las imágenes viven en un bucket S3 privado y se sirven con URLs presignadas generadas por el backend, con moderación previa por Rekognition. No es necesario para el MVP actual; incorporar una CDN en el futuro exigiría cuidar permisos y caché sobre el bucket privado | `MediaService`, `infra/terraform`, `specs/cross-cutting` |

| 30 | Instancias | **1 EC2** con **2 réplicas** de la API | `docker-compose.yml` |
| 31 | Agentes IA | La aplicación productiva no ejecuta agentes autónomos internos. Durante el desarrollo, diagnóstico, pruebas y documentación sí se utilizaron agentes de IA, incluido **OpenCode**, además de los roles históricos `AGENT-BE-01` a `AGENT-BE-06` y los agentes operativos documentados (`endpoint-builder`, `infra-builder`, `security-reviewer`, `spec-keeper`, `traceability-clerk`). | `AGENTS.md`, `PROJECT_STATUS.md`, `memoria.md` |
| 32 | Skills | **6** de proyecto (+6 wrappers): `be-api-design`, `be-architecture`, `be-data-modeling`, `be-memory`, `be-security`, `be-testing` | `.opencode/skills/`, `skills/` |

## Actualización 2026-12-08

- `POST /api/v1/products/generate-description` está implementado con Amazon Bedrock y el perfil `us.amazon.nova-lite-v1:0`; la invocación productiva está verificada en vivo en producción: `POST https://3.129.142.54.nip.io/api/v1/products/generate-description` → HTTP 200 OK, `model` = `us.amazon.nova-lite-v1:0`, `generatedAt` = `2026-12-09T03:26:30.0011101Z` (evidencia aportada por el propietario; no reproducida por el agente).
- `POST /api/v1/media/confirm` está implementado localmente como compatibilidad idempotente de la confirmación Media.
- OpenCode y herramientas MCP/integraciones de apoyo fueron utilizados como asistencia de IA/operación; Terraform y AWS CLI se utilizaron para preparar y verificar permisos IAM, el perfil cross-region de Bedrock y la operación en AWS.
- La invocación de Bedrock con el perfil `us.amazon.nova-lite-v1:0` está verificada en vivo en producción: `POST https://3.129.142.54.nip.io/api/v1/products/generate-description` → HTTP 200 OK, `model` = `us.amazon.nova-lite-v1:0`, `generatedAt` = `2026-12-09T03:26:30.0011101Z` (evidencia aportada por el propietario; no reproducida por el agente); el intento con Haiku 4.5 falló por formulario de Anthropic no enviado; la aplicación conserva el fallback manual y el rate limiting Redis.
- La última evidencia reproducible documentada de suites es histórica (`439` unitarias, `351` integración y `230` seguridad); no se declara 100% actualizado ni producción funcional completa sin reejecución y sondas fechadas.
| 33 | Otras pruebas | E2E móvil (`MobileSessionJourneyTests`; Expo Go real pendiente), concurrencia de outbox/índices y contrato OpenAPI; **no** Pact/NBomber/Chaos (prohibidos por la constitución) | `tests/UtttGo.IntegrationTests/` |
| 34 | Health / operación | `GET /health` fail-closed → 503 si MongoDB/Redis fallan; readiness en Nginx y liveness TCP 8080 en el contenedor | `Shared/Health/`, `AGENTS.md` § 8 |

## Nota sobre CDN

No se incorpora CDN de forma ficticia. El diseño vigente mantiene el bucket S3
privado y las URLs presignadas con TTL corto. Para el MVP no aporta un beneficio
que justifique el costo ni la complejidad; si se incorpora más adelante, debe
respetar el bloqueo de acceso público, firmar o autorizar el acceso a través de
la CDN y validar la invalidación de caché sobre objetos privados.
