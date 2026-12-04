# Media — Consultar asset · task

Estado de aprobación de la ficha: PENDIENTE

La aprobación funcional comunicada no levanta los gates externos de [spec](spec.md).

| ID | Tipo | Alcance | Estado |
|---|---|---|---|
| DEV-MEDIA-GET-01 | Verificación | Cotejar propiedad y firma solo para `Approved` | DONE_LOCAL |
| DEV-MEDIA-GET-02 | Externa | Verificar privacidad y expiración en AWS controlado | BLOCKED_APPROVAL |

## Autoridad y alcance
Constitución → spec → plan → tareas.
## Tareas ejecutables sin cambiar contrato
DEV-MEDIA-GET-01 está cerrada localmente.
## Tareas bloqueadas hasta decisión y gates SDD
DEV-MEDIA-GET-02 permanece bloqueada.
## Guía de ejecución con OpenCode
No ejecutar contra producción.
### Control de ejecución
| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia |
|---|---|---|---|---|---|---|
| DEV-MEDIA-GET-01 | Verificación | DONE | NO | ficha | - | local |
| DEV-MEDIA-GET-02 | Externa | BLOCKED | SI | AWS pendiente | 01 | pendiente |
