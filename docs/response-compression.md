# Compresión de respuestas

La API ASP.NET Core es la única responsable de comprimir respuestas JSON.

- Proveedores habilitados: Brotli y Gzip.
- Nivel: `CompressionLevel.Fastest` para ambos proveedores.
- Se habilita sobre HTTPS.
- Solo se comprime `application/json`.
- Nginx no comprime respuestas upstream; únicamente enruta tráfico.

La prueba de integración `JsonResponsesUseGzipWhenRequestedOverHttps` solicita
`/openapi/v1.json` con `Accept-Encoding: gzip`, verifica `Content-Encoding: gzip`
y comprueba que el JSON descomprimido supera 1 KB.
