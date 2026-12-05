# Operación de MongoDB y Redis

## MongoDB

La API crea los índices de sus módulos de forma idempotente durante el arranque.
Los inicializadores existentes usan nombres estables y `CreateManyAsync`/`CreateOneAsync`, por lo que repetir el arranque no duplica índices.

El último inicializador (`MongoIndexStartupCheck`) verifica que existan estos índices críticos antes de permitir que el host termine de arrancar:

| Colección | Índice | Motivo |
|---|---|---|
| `users` | `supabaseUserId_unique` | Una cuenta local por sujeto Supabase |
| `sellers` | `ownerUserId_unique` | Un perfil vendedor por propietario |
| `favorites` | `userId_productId_unique` | Favoritos idempotentes |
| `categories` | `normalizedName_unique` | Nombres de categoría únicos |
| `orders` | `buyerUserId_idempotencyKey_unique` | Idempotencia de pedidos |
| `notificationOutbox` | `idempotencyKey_unique` | Publicación de notificaciones idempotente |
| `orderMessages` | `orderId_authorId_idempotencyKey_unique` | Idempotencia del chat |
| `accountDeletionOperations` | `operation_id_unique` | Operaciones de baja únicas |
| `mediaAssets` | `pendingUpload_createdAt_ttl` | Limpieza de subidas pendientes después de 24 horas |

Si falta un índice crítico, MongoDB no responde o la creación de cualquier índice falla, el arranque termina con una excepción clara. No se debe desactivar el chequeo para levantar la API: corregir permisos, conectividad o el índice en MongoDB y reiniciar.

### Seed demo

El seed de categorías se habilita con `CATALOG_SEED_ENABLED=true` y usa upsert por `normalizedName`.
El seed de Admin es opcional y solo se habilita con `DEMO_ADMIN_SEED_ENABLED=true` más:

- `DEMO_ADMIN_SUPABASE_USER_ID`
- `DEMO_ADMIN_EMAIL`
- `DEMO_ADMIN_DISPLAY_NAME`

Estos valores identifican una cuenta demo ya existente en el proveedor de identidad; el seed no crea contraseñas, tokens ni secretos. No usarlo en producción. Para desarrollo local:

```bash
DEMO_ADMIN_SUPABASE_USER_ID=demo-subject \
DEMO_ADMIN_EMAIL=admin.demo@example.test \
DEMO_ADMIN_DISPLAY_NAME='Demo Admin' \
scripts/db/seed.sh
```

El script usa el perfil `local` de Compose y deja el resultado en los logs de la API.

## Redis

El Compose configura Redis con:

- `--maxmemory 256mb`
- `--maxmemory-policy noeviction`
- `--appendonly yes`
- `--appendfsync everysec`

Con `noeviction`, Redis rechaza escrituras nuevas cuando alcanza el límite en vez de borrar claves existentes. El comportamiento de la API es:

- Blacklist JWT y rate limiting sensible: fail-closed; la solicitud se rechaza si Redis no puede aplicar el control.
- Rate limiting general: fail-closed con respuesta de indisponibilidad y alerta.
- Caché de catálogo: fail-open; se consulta MongoDB y la respuesta no depende de Redis.

Si Redis se agota, revisar el consumo y las claves antes de aumentar memoria. No cambiar `noeviction` por una política que pueda eliminar blacklist JWT o contadores de rate limit sin una decisión de seguridad aprobada.

## Operación segura

- No ejecutar seeds contra Atlas o producción.
- No poner URIs, contraseñas, tokens ni service accounts en este documento, scripts o Git.
- Validar el estado de índices con el log de arranque y con `mongosh` usando credenciales fuera del repositorio.
- Después de cambiar una definición de índice, planificar la operación de MongoDB y verificar que no existan duplicados antes del reinicio.
