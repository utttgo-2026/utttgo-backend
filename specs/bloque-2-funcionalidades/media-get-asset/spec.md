# Media — Consultar asset · spec

Estado de aprobación de la ficha: PENDIENTE
Estado operativo: IMPLEMENTED_PENDING_VERIFICATION

## Identificación y autoridad

Ruta adicional fuera del Excel de 42 fichas: `GET /api/v1/media/{mediaAssetId}`.
Fue comunicada funcionalmente el 2026-11-19. No modifica el inventario original.

## Contrato funcional

- Requiere Bearer y autorización del vendedor propietario del asset.
- `200` devuelve el estado; solo `Approved` incluye una presigned GET temporal.
- `401/403/404/429/503` usan el contrato único.
- Ninguna URL ni bytes se persisten en el producto; un asset no aprobado no
  genera URL de lectura.

## Evidencia y límites

La implementación local prueba propiedad, estados y presigned con dobles y
LocalStack. No acredita denegación anónima, TTL o privacidad en AWS real.

## Escenarios

| ID | Dado | Cuando | Entonces | Estado |
|---|---|---|---|---|
| MED-GET-01 | Propietario y asset `Approved` | Consulta | Devuelve GET temporal | Implementado local candidato |
| MED-GET-02 | Asset ajeno o estado no aprobado | Consulta | No revela ni firma objeto | Implementado local candidato |

## Estado de aprobación
Aprobación funcional comunicada; seguridad, infraestructura y despliegue no aprobados.
## Responsabilidad única
Consultar estado y emitir GET temporal únicamente para `Approved`.
## Fuentes consultadas
Constitución BR-007 y `specs/phase-05-media-product-images/spec.md` IMG-05.
## Contrato aprobado
Propiedad y lectura temporal comunicadas funcionalmente; gates externos abiertos.
## Comportamiento implementado candidato
Media lee `mediaAssets` y usa el presigner S3.
## Funcionalidad requerida faltante
Validación AWS de privacidad y expiración.
## Contrato de entrada/salida
Path `mediaAssetId`; `200` con estado y URL solo si `Approved`.
## Seguridad y validaciones
JWT, propietario, estado aprobado y rate limit.
## Trazabilidad RF/RNF/AC/T-AUTH/TASK
IMG-05; DEV-MEDIA-GET-01..02.
## Matriz de brechas
MED-GET-01: implementado localmente; AWS no validado.
## Evidencia con nivel y fecha
2026-12-02, local/dobles: seguridad y OpenAPI; no acredita AWS real.
## DRIFT y decisiones pendientes
Ruta adicional sin alterar el Excel.
## Criterios de preparación para desarrollo
Validación AWS controlada antes de `VERIFIED`.
