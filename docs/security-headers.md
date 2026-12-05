# CORS y headers de seguridad

La API aplica una política CORS explícita llamada `ClientsPolicy`.

- Los orígenes se leen de `Cors:AllowedOrigins`.
- La lista por defecto está vacía, por lo que el navegador no recibe
  `Access-Control-Allow-Origin` hasta configurar un origen concreto.
- Solo se permiten `GET`, `POST`, `PUT`, `PATCH` y `DELETE`.
- Los headers permitidos son `Authorization`, `Content-Type`,
  `Idempotency-Key` y `X-Correlation-Id`.
- No se usa `AllowAnyOrigin` ni se habilitan credenciales CORS.

En variables de entorno, una entrada se expresa como
`Cors__AllowedOrigins__0=https://cliente.example`.

Todas las respuestas de la API reciben `nosniff`, `DENY`, `no-referrer`, una
`Permissions-Policy` restrictiva y CSP. La ruta `/openapi` permite únicamente
los recursos Swagger UI de `https://unpkg.com`, estilos/scripts inline propios
de esa página y la carga de su documento desde el mismo origen. Las solicitudes
con Bearer reciben `Cache-Control: no-store`.

Kestrel no emite `Server`; Nginx oculta headers upstream `Server` y
`X-Powered-By`. Nginx mantiene `server_tokens off` y no sustituye los headers
de seguridad emitidos por la API.
