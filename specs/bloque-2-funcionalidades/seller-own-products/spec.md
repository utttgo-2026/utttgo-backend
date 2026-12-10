# Mis productos del vendedor · spec

Estado de aprobación de la ficha: APROBADA por autorización explícita del propietario 2026-12-09 (solicitud de cierre documental del backend). La ruta no figura en el inventario Excel de 42 fichas; se documenta como ruta adicional según [AGENTS.md §4](../../../AGENTS.md).
Estado operativo: IMPLEMENTED (código y pruebas existentes; la verificación con MongoDB real en CI no se ha ejecutado en esta ficha).

## Identificación y autoridad

`GET /api/v1/sellers/me/products`, módulo dueño `Catalog`. Controlador [`SellerProductsController`](../../../src/UTTTGO.Api/Modules/Catalog/Controllers/SellerProductsController.cs), servicio [`ListOwnProductsService`](../../../src/UTTTGO.Api/Modules/Catalog/Application/ListOwnProductsService.cs). Relacionada con [API-011](../api-011-list-products/spec.md) (listado público) y [API-013](../api-013-create-product/spec.md) (alta de producto). Este listado es la vista de gestión del propio vendedor; no sustituye al catálogo público.

## Responsabilidad única

Devolver al vendedor autenticado los productos que publica (todos sus estados excepto `Deleted`), paginados y ordenados por fecha de creación descendente. El `sellerId` sale del perfil local autenticado (`profile.SellerId`); la ruta no admite ningún identificador de vendedor.

## Contrato

| Elemento | Decisión |
|---|---|
| Autenticación | Bearer válido, cuenta `Active`, rol `Seller` y `SellerId` presente en el perfil local. Sin token → `401`. |
| Query | `page` (defecto `1`, rango `1..10000`) y `pageSize` (defecto `20`, rango `1..50`). Valores no numéricos o fuera de rango → `400 VALIDATION_ERROR`. |
| Orden | `createdAt` descendente, desempate por `_id` ascendente (fijo, no configurable). |
| Estados incluidos | Todos los estados de producto **excepto `Deleted`** (incluye `Paused` y los que ya no están publicados en el catálogo público). |
| Éxito | `200` con `ProductListResponse`: `items`, `page`, `pageSize`, `totalCount`. Cada ítem usa `ProductResponse` (mismos campos que el catálogo público). |
| Imagen | Si el producto tiene una imagen aprobada, `imageUrl` es una URL presignada de lectura de corta duración generada por el backend; si no, `null`. |
| Privacidad | Solo productos del propio vendedor. No expone datos de otros vendedores ni de compradores. |
| Errores | `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 SELLER_ACCOUNT_NOT_ACTIVE`, `403 SELLER_ROLE_REQUIRED`, `429 RATE_LIMITED`, `503 CATALOG_UNAVAILABLE`. Todas las respuestas de error llevan `correlationId`. |

## Estado de aprobación

Aprobada en su totalidad para el contrato descrito arriba. Cualquier cambio de filtros (estado, búsqueda, categoría) o de orden requiere una revisión nueva de esta ficha; el código actual no ofrece filtros.

## Comportamiento implementado

- Lectura del perfil local con `IAuthenticatedLocalProfileReader`; los roles nunca se leen del JWT.
- El rol `Seller` es obligatorio; un comprador recibe `403 SELLER_ROLE_REQUIRED`.
- La paginación se hace en Mongo (`Skip`/`Limit`) con conteo total en la misma consulta de filtro.
- Por página se resuelven categorías y URLs de imagen aprobadas en lote; no hay consulta por producto para la imagen.
- Cualquier excepción no cancelada devuelve `503 CATALOG_UNAVAILABLE` sin detalles internos.

## Decisiones abiertas

- **Límite de peticiones:** el listado usa el gate de **escritura** (`IsAllowedForWriteAsync`, clave `catalog-write` por vendedor), no un gate de lectura. Es una decisión heredada del código actual y debe revisarse antes de cambiarla; cambiarla altera el contrato de `429`.
- **Productos `Paused`:** se incluyen en el listado propio. Si el móvil necesita filtrar por estado, requiere ficha nueva.
- **Filtros y orden:** no hay filtros por estado, búsqueda ni orden alternativo en esta ruta; `ProductListQuery` sí los admite para el catálogo público y no se reutilizan aquí.

## Escenarios Given/When/Then

| ID | Dado | Cuando | Entonces | Prueba |
|---|---|---|---|---|
| SP-01 | Vendedor con productos propios (uno `Deleted`) y uno ajeno | GET | Solo los propios no eliminados; `totalCount` cuenta solo esos. | `ListOwnProductsServiceTests.ListsOnlyTheAuthenticatedSellersProductsAndExcludesDeleted`; `CatalogEndpointTests.SellerProductsListsOnlyTheAuthenticatedSellersProducts` |
| SP-02 | Comprador autenticado sin rol `Seller` | GET | `403 SELLER_ROLE_REQUIRED`. | `ListOwnProductsServiceTests.BuyerCannotListSellerProducts`; `CatalogSecurityTests.BuyerCannotListSellerProducts` |
| SP-03 | Sin token | GET | `401 UNAUTHORIZED` sin escrituras. | `CatalogSecurityTests.WriteRoutesRequireASessionAndNeverWriteWithoutIt` (caso `GET /api/v1/sellers/me/products`) |
| SP-04 | Producto eliminado lógicamente por el vendedor | GET | No aparece en `items` ni en `totalCount`. | `CatalogEndpointTests.SellerCanLogicallyDeleteAProductAndItLeavesPublicCatalog` |
| SP-05 | `page` no numérico, `pageSize` mayor que 50 o `page` fuera de rango | GET | `400 VALIDATION_ERROR`. | Pendiente: sin prueba dedicada en el código actual. |

## Trazabilidad

| Elemento | Fuente | Código | Pruebas |
|---|---|---|---|
| Ruta y controlador | Esta ficha (ruta adicional) | `SellerProductsController.cs` | `CatalogEndpointTests`, `CatalogSecurityTests` |
| Servicio y contrato de salida | Esta ficha | `ListOwnProductsService.cs`, `ProductResponse.cs` | `ListOwnProductsServiceTests` |
| Registro DI | `Program.cs` (`IListOwnProductsService`) | `Program.cs` | Integración (arranque del host de pruebas) |
