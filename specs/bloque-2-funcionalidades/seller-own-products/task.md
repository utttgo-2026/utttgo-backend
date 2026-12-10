# Mis productos del vendedor · tareas

- [x] T1 · Servicio `ListOwnProductsService` con resolución de vendedor desde el perfil local y exclusión de productos `Deleted`.
- [x] T2 · Endpoint `GET /api/v1/sellers/me/products` en `SellerProductsController` y registro DI en `Program.cs`.
- [x] T3 · Pruebas: unitarias (`ListOwnProductsServiceTests`), integración (`CatalogEndpointTests`), seguridad (`CatalogSecurityTests`).
- [x] T4 · Ficha SDD aprobada por el propietario (2026-12-09) con escenarios SP-01 a SP-04 trazados a pruebas.
- [ ] T5 · Prueba dedicada de validación de paginación (escenario SP-05: `page` no numérico, `pageSize` > 50).
- [ ] T6 · Decidir si el listado debe usar el gate de lectura en lugar del de escritura (`catalog-write`); ver decisiones abiertas en `spec.md`.
- [ ] T7 · Verificación con MongoDB real en CI (filtro `Status != Deleted` y orden `createdAt` descendente con el índice de productos).
