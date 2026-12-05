# Media — Confirmar asset · plan

Estado de aprobación de la ficha: PENDIENTE

La aprobación funcional comunicada no equivale a aprobación integral de esta ficha;
seguridad, infraestructura y despliegue siguen pendientes según [spec](spec.md).

1. Validar sesión, rate limit y propiedad local.
2. Leer el asset `PendingUpload` desde `mediaAssets` y verificar HEAD contra el
   contrato de intención.
3. Reclamar la moderación con CAS; obtener bytes desde staging y llamar al
   adaptador de Rekognition.
4. Persistir `Approved`, `Rejected` o `ProcessingFailed`; borrar contenido
   inseguro antes de `Rejected`.
5. Responder el estado sin exponer URLs para estados no aprobados.

La ruta reutiliza `MediaService`; no crea colecciones ni accede a Catalog.
Pruebas con dobles no se consideran aceptación AWS.

## Autoridad y alcance
Constitución → spec → plan → task. Solo confirmación Media.
## Arquitectura existente
Media posee `mediaAssets` y expone contrato a Catalog.
## Componentes involucrados
`MediaService`, repositorio Mongo, S3 object store y moderador Rekognition.
## Secuencia técnica
Sesión → propiedad → HEAD → CAS → moderación → estado.
## Componentes reutilizables del Bloque 1
Contratos de error, Mongo y Redis.
## Archivos que se crearán o modificarán cuando corresponda
Sin cambios adicionales sin cerrar gates.
## Orden de implementación
Implementación local existente; validación externa después.
## Dependencias y bloqueos
IAM, S3 privado, Rekognition y aprobación operativa.
## Estrategia de pruebas
Unitarias, integración y seguridad con dobles; nunca producción.
## Seguridad, errores y observabilidad
Fail-closed y logs sin tokens, URLs completas ni bytes.
## Criterios de cierre técnico
Suites verdes, evidencia AWS controlada y aprobación documental.
