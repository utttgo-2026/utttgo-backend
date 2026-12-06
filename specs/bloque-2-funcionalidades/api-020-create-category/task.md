# API-020 — Crear categoría · task

Estado de aprobación de la ficha: APROBADA

## Autoridad y alcance

[Constitución](../../../docs/constitution.md) → [spec](spec.md) → [plan](plan.md) → tareas. Catalog escribe `categories`; no asignar rol Admin ni crear productos.

## Tareas ejecutables sin cambiar contrato

Evidencia de compatibilidad del índice: `CategoryIndexStartupTests` ejecuta dos
inicializadores y el verificador final contra MongoDB 7, incluyendo rechazo de
índices no únicos, parciales, sparse, descendentes o de collation distinta.

Las tareas DEV-API020-01..04 están READY; no se introduce slug.

## Tareas bloqueadas hasta decisión y gates SDD

| ID · tipo y objetivo | Requisito/escenario; archivos permitidos | Dependencias; acción posterior; resultado y prueba/evidencia | Estado |
|---|---|---|---|
| DEV-API020-01 · DOCUMENTAL aprobar alta | RF-12, NEW-01/02/03/04 | Contrato de body, normalización, duplicados, estado inicial, orden, HTTP e índice ratificado en `spec.md`; evidencia documental disponible. | READY |
| DEV-API020-02 · IMPLEMENTACION POST Admin | RF-12, NEW-01/02; controller, contracts, validator, service y DI | JWT/rol local Admin y body permitido; no confiar roles del cliente; evidencia en código y pruebas unitarias. | READY |
| DEV-API020-03 · IMPLEMENTACION persistencia única | RF-12, NEW-01/03/04; `MongoCategoryRepository.cs`, índices y caché | Insertar en `categories` con unicidad aprobada y caché API-019 coherente; no modificar productos; evidencia en build. | READY |
| DEV-API020-04 · QA_TECNICA fallos/seguridad | RF-12, NEW-02/03/04; pruebas unitarias y suites existentes | Verificar JWT revocado, rol ajeno, duplicado, rate limit y dependencia caída sin escritura; evidencia completa pendiente. | READY |

## Guía de ejecución con OpenCode

Leer [constitución](../../../docs/constitution.md), [spec](spec.md), [plan](plan.md); confirmar acta y modelo compartido API-019/021 antes de código.

### Control de ejecución

| ID | Tipo | Estado | Cambio técnico | Autorización | Dependencias | Evidencia de cierre |
|---|---|---|---|---|---|---|
| DEV-API020-01 | DOCUMENTAL | READY | NO | Aprobada: [spec](spec.md) | - | Evidencia documental |
| DEV-API020-02 | IMPLEMENTACION | READY | SI | Aprobada: [spec](spec.md) | DEV-API020-01 | Código y unitarias |
| DEV-API020-03 | IMPLEMENTACION | READY | SI | Aprobada: [spec](spec.md) | DEV-API020-01, DEV-API020-02 | Build Release |
| DEV-API020-04 | QA_TECNICA | READY | SI | Aprobada: [spec](spec.md) | DEV-API020-02, DEV-API020-03 | Verificación completa pendiente |
