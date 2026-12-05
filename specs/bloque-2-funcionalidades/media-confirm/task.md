# Media — Confirmar asset · task

Estado de aprobación de la ficha: PENDIENTE

La aprobación funcional comunicada no levanta los gates externos de [spec](spec.md).

| ID | Tipo | Alcance | Estado |
|---|---|---|---|
| DEV-MEDIA-CONF-01 | Verificación | Cotejar contrato, propiedad, CAS e idempotencia | DONE_LOCAL |
| DEV-MEDIA-CONF-02 | Pruebas | Cubrir fallos de S3/Rekognition y estados terminales | DONE_LOCAL |
| DEV-MEDIA-CONF-03 | Externa | Validar IAM, S3 privado y Rekognition controlado | BLOCKED_APPROVAL |

No cerrar la ficha como `VERIFIED` por pruebas de LocalStack.

## Autoridad y alcance
Constitución → spec → plan → tareas.
## Tareas ejecutables sin cambiar contrato
DEV-MEDIA-CONF-01 y DEV-MEDIA-CONF-02 están cerradas localmente.
## Tareas bloqueadas hasta decisión y gates SDD
DEV-MEDIA-CONF-03 permanece bloqueada por gates AWS.
## Guía de ejecución con OpenCode
No ejecutar contra producción; registrar evidencia sanitizada.
### Control de ejecución
| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia |
|---|---|---|---|---|---|---|
| DEV-MEDIA-CONF-01 | Verificación | DONE | NO | ficha | - | local |
| DEV-MEDIA-CONF-02 | Pruebas | DONE | SI | ficha | 01 | local |
| DEV-MEDIA-CONF-03 | Externa | BLOCKED | SI | AWS pendiente | 02 | pendiente |
