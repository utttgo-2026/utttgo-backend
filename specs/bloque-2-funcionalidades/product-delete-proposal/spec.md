# Eliminación de producto · propuesta SDD

Estado de aprobación de la ficha: PROPUESTA — PENDIENTE DE APROBACIÓN
Estado operativo: NOT_IMPLEMENTED

## Alcance

El vendedor propietario necesita una operación de baja de su producto. El código
actual no expone un método/ruta DELETE de producto. Esta propuesta no asigna
API-043, no autoriza implementación y no altera el Excel de 42 fichas.

## Decisiones pendientes

El equipo debe aprobar método/ruta, baja lógica frente a borrado físico,
tratamiento de pedidos/historial, favoritos, imágenes S3, concurrencia y códigos
HTTP. API-005 elimina la cuenta, pero no sustituye esta operación.

## Reglas que deberá respetar

- El backend deriva la identidad del vendedor desde el perfil local.
- Un actor ajeno no debe revelar la existencia del producto.
- Debe proteger pedidos activos y conservar las referencias compartidas según la
  decisión de Orders/Reviews/Chat.
- La limpieza de Media/S3 debe ser coordinada y fail-safe; no borrar bytes por
  inferencia desde Catalog.

## Estado real

No existe controlador, contrato aprobado, prueba ni ruta publicada para esta
función. La decisión requerida pertenece a Producto/API, Catalog, Orders, Media
y al aprobador del contrato.
