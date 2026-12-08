# Media — Confirmar asset · spec

Estado de aprobación de la ficha: PARCIAL
Estado operativo: IMPLEMENTED_PENDING_VERIFICATION
Implementación local: COMPLETADA; verificación IAM, S3 y Rekognition externa: PENDIENTE.

## Identificación y autoridad

Ruta adicional fuera del Excel de 42 fichas: `POST /api/v1/media/confirm`.
La ruta fue comunicada funcionalmente el 2026-11-19 como compatibilidad de
API-018. No recibe un nuevo ID API ni modifica el inventario original.

## Responsabilidad única

Confirmar una intención de subida propia, verificar el objeto staging y ejecutar
la moderación previa. Solo `Approved` puede asociarse a Catalog.

## Contrato funcional

- Autenticación Bearer; propiedad basada en el perfil local, nunca en el body.
- Entrada: `{ "mediaAssetId": "<id>" }`.
- `200` devuelve el estado persistido real, incluida la observación temporal de
  `PendingModeration`.
- `400/404/422/429/503` usan el contrato de error único según validación, asset,
  metadatos, rate limit o dependencia fallida.
- La operación es idempotente para estados terminales y comparte servicio,
  autorización, rate limit y transición CAS con API-018.

## Seguridad y estados

Se verifica HEAD, MIME, extensión y tamaño inclusivo de `1..4_000_000` bytes.
Rekognition usa la identidad AWS del entorno. Fallos de proveedor o persistencia
son fail-closed (`ProcessingFailed`); no se genera GET para estados no aprobados.

## Evidencia y límites

La implementación y las pruebas locales usan MongoDB/Redis/Testcontainers,
LocalStack y un doble de Rekognition. Esa evidencia no acredita IAM, privacidad
real de S3 ni una llamada externa de Rekognition. La ficha de API-018 sigue
siendo la dueña del contrato inventariado de completado.

## Escenarios Given/When/Then

| ID | Dado | Cuando | Entonces | Estado |
|---|---|---|---|---|
| MED-CONF-01 | Asset propio y objeto válido | Confirma | HEAD y moderación; transición CAS a estado real | Implementado local candidato |
| MED-CONF-02 | Asset ajeno, inexistente o no válido | Confirma | Rechazo sin revelar ni publicar | Implementado local candidato |
| MED-CONF-03 | Proveedor o almacenamiento falla | Confirma | `ProcessingFailed`, nunca `Approved` | Implementado local candidato |

## Pendientes

La revisión de IAM/CORS, la prueba controlada AWS, la política productiva de
umbrales y el procedimiento de recuperación requieren aprobación separada. La
ruta, el contrato y la implementación local están completos; no se declara
`VERIFIED_PRODUCTION` sin esas evidencias.

## Estado de aprobación

Aprobación funcional comunicada; seguridad, infraestructura y despliegue no aprobados.
## Fuentes consultadas

Constitución BR-007 y `specs/phase-05-media-product-images/spec.md`.
## Contrato aprobado

La ruta y su responsabilidad fueron comunicadas funcionalmente; gates externos abiertos.
## Comportamiento implementado candidato

`MediaController` delega en `MediaService` con Mongo, S3 y Rekognition por adaptadores.
## Funcionalidad requerida faltante

Aceptación AWS controlada, IAM/CORS y política productiva.
## Contrato de entrada/salida

`mediaAssetId` obligatorio; `200` estado; errores con contrato único.
## Seguridad y validaciones

JWT, propiedad local, Redis fail-closed, CAS y moderación fail-closed.
## Trazabilidad RF/RNF/AC/T-AUTH/TASK

IMG-02/03/04; DEV-MEDIA-CONF-01..03.
## Matriz de brechas

MED-CONF-01: implementado localmente; evidencia AWS pendiente.
## Evidencia con nivel y fecha

2026-12-02, local/dobles: suites Media y E2E emulado; no acredita AWS real.
## DRIFT y decisiones pendientes

Ruta adicional sin alterar el Excel; falta gate externo.
## Criterios de preparación para desarrollo

Requiere gates AWS y pruebas externas antes de `VERIFIED`.
