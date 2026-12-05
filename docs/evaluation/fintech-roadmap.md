# Roadmap de madurez fintech y seguridad

## Alcance y advertencia

UTTT-GO usa efectivo presencial y no procesa tarjetas, cuentas bancarias ni
pasarelas. Este roadmap describe controles que serían necesarios para elevar la
madurez de seguridad y resiliencia ante una futura operación financiera; no
afirma que el sistema sea fintech, que cumpla una regulación o que tenga una
certificación.

Las estimaciones son esfuerzo aproximado de ingeniería, no calendario ni costo
de proveedor. Una persona-día equivale a ocho horas y requiere revisión de
seguridad, producto y operaciones.

## Prioridades

| Prioridad | Iniciativa | Esfuerzo estimado | Estado actual | Entregable y criterio de salida |
|---|---|---:|---|---|
| P0 | Threat model, inventario de activos y respuesta a incidentes | 5–8 pd | Parcial | Abuse cases, propietarios, severidades, contactos y runbooks aprobados. |
| P0 | MFA y step-up authentication | 10–18 pd | Pendiente | MFA administrado por Supabase para cuentas privilegiadas y step-up para cambio de identidad, eliminación de cuenta, cambios de payout o acciones de alto riesgo; pruebas de recuperación y bloqueo. |
| P0 | Auditoría de acciones sensibles | 8–15 pd | Parcial | Eventos append-only con actor, acción, recurso, timestamp UTC, correlation ID y resultado; no PII innecesaria ni secretos. |
| P0 | DR probado de MongoDB, S3, EC2 y Terraform | 6–10 pd por ejercicio inicial | Procedimiento documentado | Restore en entorno temporal, evidencia de RPO/RTO, limpieza y aprobación; repetir al menos anualmente y tras cambios mayores. Ver `docs/operations/backup-dr.md`. |
| P1 | SIEM y detección de incidentes | 12–25 pd | Pendiente | Ingesta de CloudWatch/SSM/IAM/API, reglas para login anómalo, privilege change, rate-limit spikes y acceso S3; alertas con dueño y runbook. |
| P1 | KMS para datos y backups | 6–12 pd | Parcial | CMK administradas por Terraform para S3, EBS, backups y estado remoto; separación de roles, rotación, key policy revisada y prueba de restore. |
| P1 | Antifraude basado en reglas | 15–30 pd | Pendiente | Límites de velocidad por usuario/dispositivo/IP, detección de abuso de pedidos/cancelaciones, revisión manual y decisiones explicables; sin bloquear por una señal aislada. |
| P1 | Pentest independiente | 10–20 pd externos + 3–5 pd internos | Pendiente | Alcance firmado, entorno aislado, reporte técnico, severidades, retest y aceptación formal de riesgos. No sustituirlo con pruebas unitarias. |
| P2 | HSM o servicio equivalente para claves de alto impacto | 15–30 pd | Pendiente / evaluar | Decisión de necesidad, arquitectura, custodia dual, recuperación y costo. No introducir HSM solo por apariencia de cumplimiento. |
| P2 | Replicación S3 en otra región/cuenta | 8–15 pd | Opcional no habilitada | Terraform para versioning, CRR, IAM mínimo, destino protegido y restore probado; análisis de costo y retención. |
| P2 | Gestión formal de vulnerabilidades y supply chain | 8–15 pd iniciales + 1–2 pd/mes | Parcial | SBOM archivado, escaneo CVE bloqueante según severidad, actualización con SLA, verificación Cosign en despliegue y registro de excepciones. |

## Secuencia recomendada

### Fase 0: fundamento y riesgo

Completar el threat model, clasificación de datos, matriz de activos, contactos
de incidente y criterios de riesgo aceptable. Confirmar que el flujo actual de
efectivo no debe almacenar datos financieros.

### Fase 1: identidad y trazabilidad

Implementar MFA/step-up con Supabase, empezando por Admin y operaciones de
cuenta. Añadir auditoría append-only para cambios de rol, suspensión,
eliminación, cambios de producto sensibles y acciones operativas. Definir
retención, acceso de lectura y protección contra modificación.

### Fase 2: recuperación y detección

Ejecutar un restore completo según el runbook. Después integrar CloudWatch con
un SIEM o servicio equivalente, probar alertas y documentar el tiempo desde
evento hasta notificación. Configurar KMS y validar que la aplicación pueda
restaurar sin entregar claves a los contenedores.

### Fase 3: abuso financiero y validación independiente

Antes de cualquier pasarela, wallet o payout, implementar antifraude explicable,
revisión manual y límites operativos. Contratar pentest independiente y resolver
los hallazgos críticos/altos con retest documentado.

### Fase 4: resiliencia avanzada

Evaluar CRR de S3, HSM, cuenta AWS separada para backups y ejercicios de
recuperación regional. La decisión debe incluir costo, operación 24/7,
responsabilidad de claves y capacidad real de restore.

## Gates de no avance

- No añadir pagos, saldos o payout mientras MFA/step-up, auditoría, DR probado y
  pentest no tengan responsables y criterios de cierre.
- No llamar a un control “cumplido” por existir Terraform: comprobar el recurso
  aplicado, permisos efectivos y una prueba concreta.
- No usar antifraude basado únicamente en IP o dispositivo; puede generar
  falsos positivos y afectar a usuarios legítimos.
- No declarar certificación, cumplimiento PCI DSS, SOC 2, ISO 27001, BCP/DR
  probado ni equivalentes sin auditoría y alcance formal.

## Dependencias

- MFA/step-up depende del contrato móvil y de Supabase Auth.
- Auditoría y SIEM dependen de un esquema de eventos sin secretos ni PII
  excesiva, además de retención y acceso aprobados.
- KMS/HSM y CRR requieren cambios Terraform, revisión de costos y procedimiento
  de recuperación de claves.
- Antifraude requiere reglas de negocio aprobadas, métricas y un proceso de
  revisión humana.
- Pentest requiere entorno no productivo aislado, cuentas de prueba y alcance
  firmado.
