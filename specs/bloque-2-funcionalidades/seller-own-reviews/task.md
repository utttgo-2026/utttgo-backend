# Mis reseñas del vendedor · tareas

- [x] T1 · Extraer el constructor de respuesta compartido (`ListSellerReviewsService.BuildAsync`) para reutilizarlo en el listado propio.
- [x] T2 · Servicio `ListOwnSellerReviewsService` con resolución de vendedor desde el perfil local.
- [x] T3 · Endpoint `GET /api/v1/sellers/me/reviews` en `ReviewsController` y registro DI en `Program.cs`.
- [x] T4 · Pruebas: unitarias (`ReviewServiceTests`), integración (`ReviewsEndpointTests`), seguridad (`ReviewSecurityTests`) y contrato OpenAPI (`OpenApiContractTests`).
- [x] T5 · Documentación en `docs/guia-integracion-movil.md` §6.3 y snapshot `docs/openapi/media-catalog-pr33.json` regenerado.
- [x] T6 · Aprobación formal de la ficha por el propietario (2026-12-09).
- [ ] T7 · Verificación con MongoDB real (visibilidad y índice `sellerId_status_createdAt_id`) mediante `IntegrationTests` con Testcontainers en CI.
