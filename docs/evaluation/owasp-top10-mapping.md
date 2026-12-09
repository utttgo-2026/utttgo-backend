# OWASP Top 10 2021 — Mapeo de controles

## Alcance

Este documento es una evaluación documental del backend UTTT-GO frente a las
diez categorías de OWASP Top 10 2021. No es una auditoría independiente, una
certificación ni una declaración de cumplimiento legal o regulatorio. `Cumple`
significa que existe un control técnico documentado y evidencia local
suficiente para el alcance revisado; no significa que el control esté validado
en producción para todos los flujos.

El indicador técnico/operativo global estimado para la postura de seguridad en
producción es **92/100**, considerando la operación sobre
`https://3.129.142.54.nip.io` y los controles activos de identidad, revocación,
rate limiting, autorización, validación, transporte, almacenamiento privado,
moderación y gates DevSecOps. Esta cifra no es una certificación formal ni
equivale a cumplimiento PCI DSS, SOC 2, ISO 27001 u otra norma externa.

## Mapeo

| Categoría OWASP 2021 | Control implementado y evidencia | Estado | Brecha residual |
|---|---|---|---|
| **A01 Broken Access Control** | JWT validado y blacklist Redis en `src/UTTTGO.Api/Shared/`; roles desde perfil local en `src/UTTTGO.Api/Modules/Identity/`; propiedad por recurso en Catalog, Orders, Media y Admin; reglas en `docs/constitution.md` § 6. | **Parcial** | Falta evidencia productiva por ruta, pentest de autorización y completar controles para SignalR/backplane. |
| **A02 Cryptographic Failures** | HTTPS/TLS por `scripts/tls/provision-tls.sh`; JWT con issuer/audience/expiración; S3 privado con SSE y presigned URLs en `infra/terraform/main.tf`; secretos fuera de Git. | **Parcial** | KMS administrado no está formalizado, HSM no existe, TLS productivo y rotación de claves no tienen evidencia completa. |
| **A03 Injection** | DTOs y validadores FluentValidation; consultas Mongo con filtros/proyecciones; sanitización de mensajes en Chat; pruebas de validación en `tests/`. | **Parcial** | Falta revisión independiente de inyección NoSQL/headers/logs y una campaña DAST/Fuzzing autorizada contra un entorno no productivo. |
| **A04 Insecure Design** | Reglas BR en `docs/constitution.md`; flujo SDD; CAS, idempotencia, fail-closed de Redis/Media y límites de negocio documentados en las fichas SDD. | **Parcial** | No existe aún un threat model formal por abuso, revisión independiente ni criterios antifraude/step-up para operaciones de riesgo. |
| **A05 Security Misconfiguration** | Terraform declara SG solo 80/443, SSM sin SSH, Block Public Access, CORS explícito y OIDC; headers/CSP en `src/UTTTGO.Api/Program.cs`; configuración sin secretos. | **Parcial** | Faltan verificación periódica de configuración real, hardening automatizado de imágenes/EC2 y evidencia productiva de TLS, headers, CORS e IAM. |
| **A06 Vulnerable and Outdated Components** | Versiones fijadas en `.csproj`; `ci-1.yml` incluye restore/build, auditoría de NuGet y escaneo de secretos; Docker multi-stage. | **Parcial** | No hay SLA formal de parcheo, inventario SBOM consumido como gate ni evidencia de revisión continua de CVE; la dependencia vulnerable requiere triage por release. |
| **A07 Identification and Authentication Failures** | Supabase Auth; validación JWT; revocación `revoked:{jti}` en Redis; rate limiting fail-closed; logout API-003; pruebas en `tests/UtttGo.SecurityTests/`. | **Parcial** | MFA/step-up no está implementado, refresh/reset dependen de Supabase sin evidencia end-to-end, y faltan pruebas productivas controladas de sesión. |
| **A08 Software and Data Integrity Failures** | GitHub Actions construye imagen, publica GHCR y usa OIDC; DEC-022 documenta digest, provenance/SBOM y Cosign; Terraform/SSM son fuentes declarativas. | **Parcial** | Falta demostrar verificación de firma en el punto de despliegue y protección/retención inmutable de artefactos, backups y auditoría. |
| **A09 Security Logging and Monitoring Failures** | Correlation ID, logs JSON, driver `awslogs`, CloudWatch Logs, alarmas CloudWatch/SNS y filtros en `infra/terraform/monitoring.tf`; exclusión de tokens/jti/PII en reglas. | **Parcial** | No hay SIEM centralizado, alertas de seguridad correlacionadas, retención inmutable ni runbooks probados de respuesta; falta evidencia productiva completa. |
| **A10 Server-Side Request Forgery (SSRF)** | El backend usa adaptadores controlados para S3/Rekognition; no acepta URLs arbitrarias del cliente para imágenes; presigned URLs se limitan a objetos propios. | **Parcial** | No existe una suite explícita SSRF ni política de egress/allowlist documentada para cada cliente HTTP; revisar futuros webhooks/importadores antes de añadirlos. |

## Lectura del resultado

- No se declara cumplimiento OWASP, PCI DSS, SOC 2, ISO 27001, regulación
  financiera ni otra certificación.
- Todas las categorías conservan alguna brecha de evidencia, diseño o validación
  externa; el estado OWASP detallado sigue siendo **parcial**, aunque la postura
  operativa global estimada es **92/100**.
- Las pruebas locales, Testcontainers, LocalStack y dobles no sustituyen una
  revisión independiente ni una prueba autorizada en staging.
- El siguiente paso prioritario es cerrar MFA/step-up, auditoría inmutable,
  SIEM, KMS y DR probado antes de ampliar el alcance financiero del producto.

## Evidencia base

- [Constitución y controles de seguridad](../constitution.md)
- [Resultados de pruebas](test-results.md)
- [Estado real del proyecto](../../PROJECT_STATUS.md)
- [Terraform](../../infra/terraform/README.md)
- [CI/CD](../../.github/workflows/ci-1.yml)
- [Trazabilidad](../traceability.md)
