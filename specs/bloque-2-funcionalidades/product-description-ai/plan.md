# Generación de descripciones con Bedrock · plan

Estado de aprobación de la ficha: APROBADA PARA IMPLEMENTACIÓN

## Autoridad y alcance

Constitución → spec → plan → task. Solo cubre la propuesta editable de
`POST /api/v1/products/generate-description`; no persiste productos ni sustituye
Catalog.

## Arquitectura existente

Catalog valida la entrada y autoriza el perfil local Seller. Redis aplica la
cuota `ai-description`; Bedrock se consume mediante un adaptador de
infraestructura con credenciales del Instance Profile.

## Componentes involucrados

`ProductsController`, `GenerateProductDescriptionService`,
`BedrockProductDescriptionGenerator`, `RedisProductDescriptionRateLimitGate`,
FluentValidation, OpenAPI y Terraform IAM.

## Secuencia técnica

Bearer → perfil local → cuenta/rol → validación → rate limit Redis → Bedrock →
salida saneada → respuesta editable. Cualquier fallo de Bedrock devuelve
`503 AI_DESCRIPTION_UNAVAILABLE` y permite edición manual.

## Componentes reutilizables del Bloque 1

Contrato único de error, lectura de perfil autenticado, Redis fail-closed,
correlation ID y cadena de credenciales AWS por Instance Profile.

## Archivos que se crearán o modificarán cuando corresponda

Implementación existente en `src/UTTTGO.Api/Modules/Catalog/`, snapshot
OpenAPI, guía móvil, política IAM `catalog-bedrock-description` y pruebas con
dobles. La aplicación de IAM y la invocación controlada AWS requieren evidencia
separada.

## Orden de implementación

Contrato/DTO → validador → servicio/autorización → rate limit → adaptador
Bedrock → OpenAPI → pruebas → documentación móvil → verificación AWS autorizada.

## Dependencias y bloqueos

Perfil de inferencia disponible en `us-east-2`, permiso IAM efectivo,
credenciales del entorno, cuenta de prueba y autorización operativa para una
invocación real.

## Estrategia de pruebas

Unitarias con doble de Bedrock para éxito, salida inválida, timeout, 401/403,
429 y 503. CI no llama AWS real; la prueba externa debe ser controlada y no
registrar prompts, respuestas ni credenciales.

## Seguridad, errores y observabilidad

Roles se leen del perfil local, campos desconocidos se rechazan, el prompt trata
los valores del usuario como datos, y los logs solo incluyen modelo,
correlationId, duración y resultado.

## Criterios de cierre técnico

Implementación local, OpenAPI, pruebas y guía móvil alineados. La verificación
productiva requiere evidencia fechada de Terraform/AWS CLI, IAM efectivo,
perfil disponible e invocación real.
