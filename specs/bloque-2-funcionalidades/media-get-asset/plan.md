# Media — Consultar asset · plan

Estado de aprobación de la ficha: PENDIENTE

La aprobación funcional comunicada no equivale a aprobación integral de esta ficha;
seguridad, infraestructura y despliegue siguen pendientes según [spec](spec.md).

1. Validar JWT, perfil local y propiedad del asset.
2. Leer el estado desde `mediaAssets`.
3. Si y solo si es `Approved`, generar presigned GET de corta duración.
4. Responder sin almacenar la URL.

Media es dueño de la colección y del presigner; Catalog consume el resultado
por contrato, sin leer `mediaAssets`.

## Autoridad y alcance
Constitución → spec → plan → task. Solo lectura Media.
## Arquitectura existente
Media es dueño de `mediaAssets` y del presigner.
## Componentes involucrados
`MediaService`, Mongo y S3 object store.
## Secuencia técnica
Sesión → propiedad → estado → presigned GET.
## Componentes reutilizables del Bloque 1
Contratos de error, Mongo y Redis.
## Archivos que se crearán o modificarán cuando corresponda
Sin cambios adicionales sin cerrar gates.
## Orden de implementación
Implementación local existente; validar AWS después.
## Dependencias y bloqueos
Privacidad S3, TTL y aprobación operativa.
## Estrategia de pruebas
Unitarias, integración y seguridad con dobles; nunca producción.
## Seguridad, errores y observabilidad
No firmar estados no aprobados ni registrar URLs completas.
## Criterios de cierre técnico
Prueba AWS controlada y aprobación documental.
