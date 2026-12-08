# Generación de descripciones con Bedrock · tareas

Estado de aprobación de la ficha: APROBADA

Estado de implementación: COMPLETADO_LOCAL. Estado de verificación externa: PENDIENTE.

## Autoridad y alcance

Constitución → spec → plan → task. Solo la ruta de generación asistida de
descripciones; no modifica el contrato de creación/edición de productos.

## Tareas ejecutables sin cambiar contrato

| ID · clase/objetivo | Requisito y componentes | Criterio de cierre/evidencia | Estado |
|---|---|---|---|
| DEV-AI-01 · contrato y validación | Ruta, DTO, validador y OpenAPI | Evidencia: contrato alineado con código y snapshot OpenAPI fechado 2026-12-08. | DONE |
| DEV-AI-02 · autorización | Perfil local, rol `Seller` y cuenta `Active` | Evidencia: servicio y pruebas unitarias fechadas 2026-12-08. | DONE |
| DEV-AI-03 · rate limit y fallback | Redis `ai-description`, `503` manual | Evidencia: gate y servicio revisados 2026-12-08. | DONE |
| DEV-AI-04 · adaptador | Bedrock con perfil `us.anthropic.claude-haiku-4-5-20251001-v1:0` | Evidencia: adaptador y doble local revisados 2026-12-08. | DONE |
| DEV-AI-05 · documentación | Guía Expo/React Native y fallback manual | Evidencia: guía móvil actualizada 2026-12-08. | DONE |

## Tareas bloqueadas hasta decisión y gates SDD

| ID · clase/objetivo | Requisito y componentes | Criterio de cierre/evidencia | Estado |
|---|---|---|---|
| DEV-AI-06 · IAM externa | Política `catalog-bedrock-description` | Obtener evidencia Terraform/AWS CLI de política efectiva, sin CI local. | BLOCKED |
| DEV-AI-07 · invocación externa | Perfil disponible e invocación controlada | Evidencia requerida: cuenta de prueba y reporte sanitizado sin prompts/respuestas. | BLOCKED |

## Guía de ejecución con OpenCode

Validar documentación y pruebas con dobles localmente. No ejecutar invocaciones
contra producción ni registrar secretos, prompts o respuestas completas.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-AI-01 | CONTRATO | DONE | SI | ficha aprobada | - | 2026-12-08; [código y OpenAPI](../../../src/UTTTGO.Api/Modules/Catalog/Controllers/ProductsController.cs); resultado local |
| DEV-AI-02 | SEGURIDAD | DONE | SI | ficha aprobada | DEV-AI-01 | 2026-12-08; [servicio](../../../src/UTTTGO.Api/Modules/Catalog/Application/GenerateProductDescriptionService.cs); resultado local |
| DEV-AI-03 | RATE_LIMIT | DONE | SI | ficha aprobada | DEV-AI-02 | 2026-12-08; [gate Redis](../../../src/UTTTGO.Api/Modules/Catalog/Infrastructure/RedisProductDescriptionRateLimitGate.cs); resultado local |
| DEV-AI-04 | INTEGRACION | DONE | SI | ficha aprobada | DEV-AI-02 | 2026-12-08; [adaptador Bedrock](../../../src/UTTTGO.Api/Modules/Catalog/Infrastructure/BedrockProductDescriptionGenerator.cs); resultado local |
| DEV-AI-05 | DOCUMENTACION | DONE | NO | ficha aprobada | DEV-AI-01, DEV-AI-04 | 2026-12-08; [guía móvil](../../../docs/guia-integracion-movil.md); artefacto documental |
| DEV-AI-06 | IAM_EXTERNA | BLOCKED | SI | Pendiente: aprobación operativa AWS | DEV-AI-05 | PENDIENTE |
| DEV-AI-07 | DEPENDENCIA_EXTERNA | BLOCKED | SI | Pendiente: autorización de entorno | DEV-AI-06 | PENDIENTE |

Los estados locales no equivalen a una afirmación de producción 100% verificada.
