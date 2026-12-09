# Mis reseñas del vendedor · spec

Estado de aprobación de la ficha: APROBADA por autorización explícita del propietario 2026-12-09 (solicitud para la entrega de Expo). La ruta no proviene del acta de API-031 y queda registrada aquí como ruta adicional según AGENTS.md §4.
Estado operativo: IMPLEMENTED_PENDING_VERIFICATION (pruebas locales con dobles; sin Mongo real en esta sesión).

## Identificación y autoridad

`GET /api/v1/sellers/me/reviews`, módulo dueño `Reviews`. Ruta nueva fuera del inventario Excel de 42 fichas: [AGENTS.md §4](../../../AGENTS.md) exige ficha y aprobación para rutas adicionales, por eso se documenta aquí. Relacionada con [API-031](../api-031-list-seller-reviews/spec.md) (listado público) y [API-030](../api-030-create-review/spec.md) (creación).

## Responsabilidad única

Devolver al vendedor autenticado las reseñas visibles que recibió sus productos. No acepta ningún identificador de vendedor en la entrada: el `sellerId` sale del perfil local (`profile.SellerId`), nunca de la ruta ni del cliente.

## Contrato

| Elemento | Decisión |
|---|---|
| Autenticación | Bearer válido, cuenta `Active`, rol `Seller` y `SellerId` presente en el perfil local. |
| Query | `page` (defecto 1, máximo 1000) y `pageSize` (defecto 20, máximo 50), igual que API-031. |
| Éxito | `200` con `SellerReviewsResponse`: `items`, `page`, `pageSize`, `totalCount`, `averageRating`, `ratingBreakdown`. |
| Visibilidad | Solo reseñas con `moderationStatus = APPROVED`. Las ocultas o rechazadas por un administrador no aparecen ni en los contadores. |
| Privacidad | Sin `buyerUserId`, sin `orderId`, sin datos personales. Mismos campos que el listado público. |
| Errores | `400 VALIDATION_ERROR`, `401 UNAUTHORIZED`, `403 ACCOUNT_NOT_ACTIVE`, `403 SELLER_ROLE_REQUIRED`, `429 RATE_LIMITED`, `503 REVIEW_UNAVAILABLE`. |

## Escenarios Given/When/Then

| ID | Dado | Cuando | Entonces |
|---|---|---|---|
| MINE-01 | Vendedor con dos reseñas propias y una ajena | GET | Solo las propias, promedio y desglose sobre las propias. |
| MINE-02 | Comprador sin rol Seller | GET | `403 SELLER_ROLE_REQUIRED`. |
| MINE-03 | Sin token | GET | `401 UNAUTHORIZED`. |
| MINE-04 | Reseña oculta por administrador | GET | No aparece en `items` ni en `totalCount`. |

## Decisiones abiertas

- Si el vendedor debe ver sus reseñas ocultas o rechazadas (con estado) queda pendiente; hoy solo ve las visibles.
- El `sellerId` se resuelve desde el perfil local, lo que implica que un vendedor sin `SellerId` recibe `403`.
