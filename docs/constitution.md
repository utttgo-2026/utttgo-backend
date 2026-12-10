# constitution.md — Backend UTTT-GO
> Versión 2.10 · Archivo raíz de la metodología Spec-Driven Development
> v2.10: DEC-025 aprobada por el propietario (2026-12-10): hasta dos instancias EC2 de la API (primaria con Nginx/TLS/Redis y 2 réplicas; secundaria con 1 réplica), Redis compartido por IP privada con contraseña y Security Group limitado a sí mismo. Supera a DEC-018 en el número de instancias y en el costo $0. Mantiene nube, stack y reglas de negocio.
> DEC-024: Supabase emite las credenciales. Identity media la renovación para Expo Go según la excepción aprobada; recuperación por enlace y verificación de correo siguen en Supabase.
> v2.7: la imagen de la API se construye en GitHub Actions y se publica en GHCR con el tag del commit; la EC2 solo descarga y levanta contenedores (`docker compose pull api && docker compose up -d --no-build`).
> v2.7: DEC-022: la imagen de la API se construye en GitHub Actions y se publica en GHCR con el tag del commit; la EC2 solo descarga y levanta contenedores (`docker compose pull api && docker compose up -d --no-build`). Motivo: el build de .NET en la t3.micro (1 vCPU / 1 GiB) tardaba ~29-45 min y el run de CD 44255395753 se canceló por timeout, dejando el stack caído. No cambia nube, stack, contratos API ni reglas de negocio.
> v2.6: cierre de la infraestructura AWS en la cuenta real (DEC-020 y DEC-021): despliegue CD-1 por AWS Systems Manager con el puerto 22 cerrado, Budget de costo con alerta institucional, CORS de S3 estricto y logs de contenedores en CloudWatch Logs con el driver `awslogs` de Docker. No cambia nube, stack, contratos API ni reglas de negocio.
> v2.5: el propietario del producto aprobó DEC-019: retirada funcional de API-016 sin alterar el inventario Excel, identidad propia del vendedor (`sellers._id` + `ownerUserId` único), ficha nueva `GET /api/v1/sellers/me` y alcance del Sprint 1 de la fase 03 (autoactivación y perfil de negocio, sin imágenes). No cambia nube, stack ni reglas de negocio.
> v2.4: el equipo aprobó el cambio de nube Microsoft Azure → Amazon AWS (DEC-018) para garantizar costo cero y escalabilidad académica; infraestructura en `infra/terraform` con proveedor AWS. Los contratos API contradictorios siguen sin quedar aprobados por este cambio.
> Todo archivo del proyecto (AGENTS.md, memoria.md, spec.md, plan.md, task.md, skills) debe estar alineado con este documento.
> Cualquier decisión aquí listada como **innegociable** no puede revertirse sin una nueva versión explícita de este archivo.

---

## 1. Identidad del proyecto

| Campo | Valor |
|---|---|
| Nombre | UTTT-GO — Backend API |
| Tipo | REST API + WebSocket + Push Notifications |
| Dominio | Venta de alimentos universitarios en la UTTT |
| Propuesta de valor | Buscar y comparar alimentos publicados independientemente por distintos vendedores |
| Versión actual | 2.0 — Arquitectura y reglas de negocio definidas |
| Repositorio | `utttgo-backend` (por confirmar URL) |
| Equipo | 4 integrantes del equipo de software UTTT |

---

## 2. Stack tecnológico canónico (innegociable)

| Capa | Tecnología | Versión mínima | Notas |
|---|---|---|---|
| Lenguaje | C# | 14 | Incluido en .NET 10 |
| Runtime / Framework | .NET 10 + ASP.NET Core | 10 LTS | Minimal API o Controllers según módulo |
| Arquitectura | Monolito Modular | — | Un solo despliegue, módulos con fronteras estrictas (§ 4) |
| Nube | Amazon AWS | — | Proveedor cloud autorizado (DEC-018 resuelta en v2.4); región `us-east-2` |
| Cómputo | EC2 t3.micro (Ubuntu 24.04 LTS) + Docker Compose | — | Primaria (us-east-2b) con 2 réplicas Compose y secundaria (us-east-2a) con 1 réplica, ambas en la API (DEC-025, v2.10); antes, una sola instancia (DEC-018) |
| Balanceo | Nginx en la instancia + Elastic IP | — | Obligatorio: la API debe ser stateless; requisitos § 15 del PDF académico |
| IaC | Terraform | 1.9+ | Toda la infraestructura AWS en `infra/terraform` |
| Base de datos | MongoDB Atlas (NoSQL) | 7.x | Driver oficial `MongoDB.Driver`; TLS en entornos no locales |
| Autenticación | Supabase Auth | Managed | JWT firmados por Supabase; roles en perfil local |
| Redis | Redis (contenedor Docker en la primaria, compartido con la secundaria por IP privada y contraseña) | 7.x | Caché + Rate Limit distribuido + Blacklist JWT; sin ElastiCache (DEC-025, v2.10) |
| Tiempo real | SignalR | Incluido en ASP.NET Core 10 | Requiere backplane por el balanceador (§ 10) |
| Almacenamiento de imágenes | Amazon S3 + URLs presignadas | S3 API | Bucket **privado**; presigned PUT/GET generadas **solo** por el backend |
| Moderación de contenido | Amazon Rekognition API | API AWS | Moderación previa a la publicación de imágenes; llamada desde el backend con la identidad AWS del entorno |
| Notificaciones push | Firebase Cloud Messaging (FCM Admin SDK) | SDK oficial .NET | El backend es el único emisor |
| Contenerización | Docker + Docker Compose | 25+ | Entorno local obligatorio |
| CI | GitHub Actions | — | Mínimo: lint, build, tests en PR |
| Versión de API | `/api/v1` | — | Prefijo obligatorio en todas las rutas |

---

## 3. Reglas de negocio innegociables

Estas reglas son **duras**: ninguna `spec.md`, `plan.md` ni implementación puede contradecirlas.

| ID | Regla | Implicación técnica |
|---|---|---|
| **BR-001** | **No existe carrito de compras.** La compra es directa e individual. | Prohibido crear entidades, endpoints o estados de carrito. El checkout se ejecuta sobre un producto publicado por un vendedor. |
| **BR-002** | Cada pedido corresponde a **un único producto publicado por un vendedor** con su cantidad. | Un `Order` referencia un solo `productId` y conserva el precio aplicable de forma segura; no hay pedidos multi-vendedor ni multi-producto. El contrato definitivo de Orders requiere conciliación. |
| **BR-003** | El **único método de pago es efectivo presencial**. | No se integra pasarela de pago. `PaymentMethod` es un valor fijo `Cash`. El backend no procesa, valida ni almacena datos financieros. |
| **BR-004** | **No existen menús ni horarios.** | Prohibidas entidades, campos y validaciones de menú, horario, franja o disponibilidad temporal. La disponibilidad depende del estado y existencias del producto. Los ingredientes del alimento no constituyen un menú. |
| **BR-005** | La propuesta de valor central es **comparar opciones de distintos vendedores** al buscar un alimento. | La búsqueda y los filtros presentan productos propios de cada vendedor con sus ingredientes, precios y calificaciones disponibles del producto y vendedor; no se exige equivalencia exacta ni producto maestro compartido. |
| **BR-006** | **Cada vendedor posee y administra sus propios productos/publicaciones.** | El producto pertenece a un vendedor e incluye su precio, existencias y estado. No existe relación obligatoria producto canónico → ofertas de varios vendedores. |
| **BR-007** | Toda imagen se sube a Amazon S3 mediante **URL presignada generada por el backend** y se **modera antes de publicarse**. | El cliente nunca recibe claves de storage; ver § 7. |
| **BR-008** | Las notificaciones push se envían **exclusivamente** por el backend vía FCM Admin SDK. | Ver § 8. |
| **BR-009** | El comprador no determina precio, total, estado, `userId`, `sellerId` ni roles. | Un vendedor propietario puede solicitar cambios de precio, existencias y publicación de su producto mediante contratos autorizados y validados; el backend deriva identidades, verifica propiedad y controla transiciones. No se confía en importes/estados aportados durante la compra. |
| **BR-010** | El precio mostrado y cobrado corresponde al producto del vendedor seleccionado. | El backend consulta el precio vigente y calcula el total como `price × quantity`; la política de concurrencia y snapshot de precio en Orders queda por diseñar. |
| **BR-011** | Eliminar una cuenta implica eliminar la información perteneciente al usuario. | Para un vendedor incluye productos, publicaciones, contenido e historial propios. El tratamiento de registros compartidos, como pedidos del otro participante, y la ejecución coordinada quedan pendientes de diseño; no se presume retención de datos propios. |
| **BR-012** | El historial de chat es temporal. | Se conserva mientras el pedido está en curso y se elimina dentro de los tres días posteriores a su finalización. El disparador exacto y mecanismo de purga se definen en el diseño de Chat. |
| **BR-013** | El usuario puede recuperar una contraseña olvidada por enlace enviado a su correo registrado. | Supabase Auth gestiona credenciales; decidir si el flujo requiere endpoint backend nuevo antes de exponerlo. |

---

## 4. Arquitectura: monolito modular

1. **Un solo artefacto desplegable** (API), organizado internamente en módulos de dominio con fronteras explícitas.
2. **Módulos previstos**: `Identity`, `Users`, `Sellers`, `Catalog` (productos por vendedor y categorías), `Orders`, `Reviews`, `Favorites`, `Notifications`, `Chat`, `Media`, `Admin`. La separación técnica de un módulo `Offers` ya no es obligatoria; requiere justificación si se propone.
3. **Regla de frontera**: un módulo no accede a las colecciones ni a los repositorios de otro módulo. La comunicación es mediante interfaces de aplicación/contratos publicados por el módulo dueño.
4. **Shared kernel mínimo**: solo tipos transversales (resultados, contratos de error, primitivas). Nada de lógica de negocio compartida.
5. **Cada módulo** contiene sus propias capas: `Endpoints/Controllers`, `Application/Services`, `Domain`, `Infrastructure/Repositories`, `Contracts/DTOs`, `Validators`.
6. **Sin base de datos compartida por conveniencia**: cada módulo es dueño de sus colecciones MongoDB (documentado en `memoria.md`).
7. **Dependencias entre módulos** deben ser acíclicas y quedar registradas en `memoria.md`.
8. **Servicios stateless**: no se guarda estado de sesión en memoria del proceso; estado efímero vive en Redis para soportar el balanceador.

---

## 5. Principios de arquitectura

1. **Separación de responsabilidades** — Endpoints/Controllers reciben peticiones; Services contienen lógica de negocio; Repositories acceden a datos. Nunca lógica de negocio en Controllers.
2. **Sin confianza en el cliente** — `userId`, `sellerId`, `total` y `roles` del body se ignoran o rechazan; precio, stock y disponibilidad solicitados por un vendedor se validan y autorizan por propiedad. Para pedidos se toman precio y estado del servidor, nunca de importes enviados por el comprador.
3. **Validación server-side obligatoria** — Toda entrada pasa por validadores explícitos antes de tocar la base de datos.
4. **Paginación en todos los listados** — `page` + `pageSize` (máximo configurable). Nunca devolver colecciones ilimitadas.
5. **Idempotencia donde sea posible** — Operaciones críticas (crear perfil local, publicar producto, confirmar entrega y eliminar cuenta) deben ser seguras de reintentar.
6. **Logging estructurado** — JSON con `correlationId` en cada request. Ningún log contiene contraseñas, tokens, datos personales sensibles ni claves de AWS/S3/FCM.
7. **Fail-closed en seguridad** — Ver § 6.3. Si Redis no responde, la revocación de tokens no se ignora silenciosamente.
8. **Infraestructura como código** — Ningún recurso AWS de staging/producción se crea a mano. Todo vive en Terraform (§ 9).

---

## 6. Seguridad — reglas no negociables

### 6.1 Reglas generales
- HTTPS en todos los entornos (incluido desarrollo con certificado local).
- Secretos solo en variables de entorno de la instancia/contenedor. Prohibido en código fuente, archivos comiteados, Terraform con valores reales o logs.
- JWT validado en cada request: firma, issuer, audience, expiración y lista de revocados (Redis).
- Autorización por recurso: comprobar que el recurso pertenece al usuario autenticado, no solo que el usuario tiene el rol correcto.
- Rate limiting distribuido en todas las rutas públicas, más estricto en `/auth/*`.
- `correlationId` generado por middleware al inicio de cada request y propagado a todos los logs.
- CORS con orígenes explícitos; prohibido `*` en producción.
- Los roles **nunca** se leen del JWT; se leen del perfil local en MongoDB.

### 6.2 Redis: tres usos con namespaces separados

| Uso | Namespace | TTL |
|---|---|---|
| Blacklist JWT | `revoked:{jti}` | Igual al tiempo restante hasta `exp` |
| Caché | `cache:{recurso}:{clave}` | Configurable por recurso (inicio: 60 s catálogo) |
| Rate limiting distribuido | `ratelimit:{policy}:{partición}` | Ventana de la política |

### 6.3 Matriz de degradación si Redis no responde

| Uso | Comportamiento | Resultado |
|---|---|---|
| Blacklist JWT | **Fail-closed** | Rechazar el token (`401`/`503`) |
| Rate limit en `/auth/*` | **Fail-closed** | Rechazar requests de autenticación |
| Rate limit general | **Fail-closed con alerta** | Responder `503` y registrar incidente |
| Caché | **Fail-open** | Ir a MongoDB y registrar degradación |

---

## 7. Almacenamiento de imágenes y moderación (innegociable)

- **Amazon S3 es el único destino** para imágenes de producto; el bucket es **privado** (Block Public Access activado; sin políticas de lectura anónima).
- **Las URLs presignadas solo las genera el backend** con el Instance Profile de la EC2. El cliente nunca recibe claves del bucket (`aws_access_key_id`, `aws_secret_access_key`) ni tokens de amplio alcance.
- La presigned de escritura debe ser de **alcance mínimo**: un único objeto, permiso de escritura, TTL corto (≤ 5 minutos), content-type obligatorio y tamaño restringido por política del bucket/validación backend.
- **Ningún objeto es público.** La lectura de imágenes aprobadas se sirve mediante presigned GET de corta duración generadas por el backend.
- **Flujo obligatorio de subida y moderación**:
  1. El cliente solicita intención de subida al backend.
  2. El backend valida JWT, MIME permitido, extensión y tamaño; crea el registro `mediaAssets` en estado `PendingUpload` y devuelve una **presigned PUT** sobre la carpeta de staging del bucket.
  3. El cliente sube la imagen **directamente** a S3 (subida cubierta por CORS configurado en Terraform; no hay URL anónima de lectura).
  4. El cliente notifica la finalización; el backend invoca **Amazon Rekognition**.
  5. Si es segura → estado `Approved`; si no → se elimina el objeto y estado `Rejected`.
  6. Solo un `mediaAssetId` en estado `Approved` puede asociarse a un producto publicado.
- La moderación es **previa a la publicación**; una imagen no moderada nunca es visible.
- Sin moderación o con error de Rekognition se aplica **fail-closed**: la imagen permanece no publicada.

---

## 8. Notificaciones (innegociable)

- **Firebase Cloud Messaging (FCM Admin SDK)** es el único mecanismo de push.
- Las credenciales del service account se leen desde variables de entorno de la instancia/contenedor; nunca se comitean.
- El backend registra y depura `deviceTokens` por usuario; los tokens inválidos se eliminan tras el error de FCM.
- El cliente **no** envía notificaciones directamente a FCM ni conoce el service account.
- Las notificaciones son el resultado de eventos de dominio (cambio de estado de pedido, mensaje de chat, etc.), nunca de lógica en el cliente.
- Las notificaciones deben ser idempotentes: un reintento no genera duplicados visibles.

---

## 9. Infraestructura, despliegue e IaC

- **Hasta dos instancias EC2 t3.micro** (Ubuntu 24.04 LTS) con **Elastic IP fija** en la primaria (DEC-025, v2.10). La **primaria** (`us-east-2b`, `Role=primary`) ejecuta Nginx con TLS, Redis y 2 réplicas de la API; la **secundaria** (`us-east-2a`, `Role=secondary`) ejecuta 1 réplica de la API y usa el Redis de la primaria por IP privada. Región obligatoria: `us-east-2`. El costo ya **no es $0 garantizado**: la alerta de presupuesto vigila cualquier cargo.
- **Escalabilidad académica**: dentro de cada instancia, **Docker Compose** levanta réplicas del contenedor de la API; **Nginx en la primaria** las balancea junto con la IP privada de la secundaria («balanceador o similar» del PDF académico § 13). Sin ALB ni Auto Scaling Groups.
- **Redis compartido** (DEC-025): publicado solo en la IP privada de la primaria, con `requirepass`; el Security Group admite 6379 y 8080 únicamente desde sí mismo. Redis es un punto único: sin él, ambos nodos fallan cerrados en blacklist JWT y rate limit de `/auth` (§ 6.1).
- La API es **stateless**; cualquier estado efímero va a Redis (contenedor del mismo `docker-compose.yml`).
- **SignalR requiere backplane** (backplane Redis contenerizado) para funcionar con múltiples réplicas detrás del Nginx.
- **Terraform** declara toda la infraestructura en `infra/terraform`: EC2 + EIP, Security Group (**80/443; el 22 permanece CERRADO**), bucket S3 privado (Block Public Access y **CORS con lista estricta de orígenes, vacía por defecto**), rol/Instance Profile IAM (CloudWatch Logs y SSM), log group, documento SSM de despliegue y Budget de costo con alerta. Sin secretos en el código Terraform.
- **Acceso y despliegue sin SSH**: la administración de la instancia y el despliegue CD-1 se hacen por **AWS Systems Manager** (`send-command` sobre un documento SSM declarado en Terraform). El puerto 22 no se abre y no hay llaves SSH en la instancia ni en los secretos del repositorio (DEC-020).
- **Autenticación de CI en AWS**: CD-1 usa OIDC de GitHub Actions con un rol IAM de privilegio mínimo, trust policy restringida al repositorio, rama y environment de producción, y `id-token: write`. El usuario IAM con claves (`utttgo-<env>-github-actions-deploy`) queda como fallback temporal hasta validar OIDC en producción; después se revocan sus claves y se elimina por Terraform (DEC-020/DEC-023).
- **Alerta de costo**: existe un **AWS Budget** (tipo COST, mensual, umbral 0 %) con suscriptor institucional, `prevent_destroy` y correo inyectado por variable externa no versionada; el objetivo de costo $0 se vigila automáticamente (DEC-020).
- **Logs de contenedores**: la salida de los contenedores se publica en **CloudWatch Logs** (`/utttgo/api/<env>`) con el driver nativo `awslogs` de Docker y el Instance Profile de la instancia (IMDSv2, sin claves en la imagen). En la EC2 `docker compose logs` no está disponible: el comando operativo es `aws logs tail /utttgo/api/dev` (DEC-021).
- **El estado de Terraform nunca se comitea** (`*.tfstate*` ya excluido por `.gitignore`); el backend remoto (S3 + DynamoDB) es un refactor obligatorio antes del entorno de producción.
- Prohibido crear o modificar recursos manualmente en el AWS de staging/producción. Cambios fuera de Terraform se consideran incidentes.
- MongoDB Atlas se aprovisiona por su propio mecanismo; connection strings solo por variables de entorno de la instancia, nunca en código ni Terraform.
- Promoción entre entornos mediante pipeline, no mediante cambios manuales.

---

## 10. Tiempo real (SignalR)

- SignalR se usa para estado de pedido y chat.
- Los grupos de conexión se derivan de identidades autorizadas (`userId`, `orderId`), nunca de IDs enviados sin validar.
- Con balanceador y múltiples instancias, el backplane es obligatorio.
- La reconexión y el estado deben residir en Redis/MongoDB, no en memoria del proceso.

---

## 11. Convenciones de código

| Aspecto | Convención |
|---|---|
| Idioma del código | Inglés (variables, clases, métodos, comentarios técnicos) |
| Idioma de la documentación | Español (specs, planes, tasks, ADRs) |
| Formato de fechas | ISO 8601 UTC (`2026-10-13T12:00:00Z`) |
| Dinero | Decimal en MXN; nunca `float` o `double` para precios |
| IDs | `ObjectId` de MongoDB, representado como `string` en JSON |
| Enums | PascalCase, valores estables (no cambiar una vez publicados) |
| Nombres de colecciones MongoDB | camelCase plural (`users`, `products`, `orders`); `offers` fue parte del diseño histórico superado |
| Nombres de endpoints | kebab-case en ruta, camelCase en JSON |
| Versión de API | Prefijo `/api/v1` obligatorio; cambiar solo con breaking change |
| Formato / lint | `dotnet format` debe pasar; gate en CI |

---

## 12. Roles del sistema

| Rol | Descripción | Cómo se asigna |
|---|---|---|
| `Buyer` | Comprador — rol por defecto al registrarse | Automático en registro |
| `Seller` | Vendedor activo | Autoactivación al completar nombre de negocio, descripción y punto de recogida; sin aprobación administrativa previa en el MVP (DEC-002). El rol se asigna desde el backend al perfil local, nunca desde el cliente. |
| `Admin` | Administrador de la plataforma | Asignado manualmente; nunca desde cliente |
| Ninguno de los anteriores puede ser enviado desde el cliente | — | — |

---

## 13. Máquina de estados de pedido

Cada pedido corresponde a **un solo producto de un vendedor** (BR-001, BR-002) y el pago es **en efectivo al entregar** (BR-003).

```
Pending → Accepted → InPreparation → Ready → Delivered   (Delivered = pago en efectivo recibido)
Pending → Rejected            (terminal)
Pending → CancelledByBuyer    (terminal)
Accepted → CancelledByBuyer   (solo si el equipo lo aprueba)
```
Transiciones inválidas retornan `409 Conflict`. No se agregan estados de pago online.

---

## 14. Gestión de errores

| Código | Significado | Cuándo usarlo |
|---|---|---|
| 400 | Bad Request | Validación de entrada fallida |
| 401 | Unauthorized | Token ausente, inválido, expirado o revocado |
| 403 | Forbidden | Token válido pero sin permiso para el recurso |
| 404 | Not Found | Recurso inexistente o no visible para el actor |
| 409 | Conflict | Conflicto de negocio (duplicado, transición inválida) |
| 422 | Unprocessable Entity | Datos válidos en forma pero inválidos en semántica de negocio |
| 429 | Too Many Requests | Rate limit excedido |
| 502/503 | Bad Gateway / Service Unavailable | Dependencia externa caída (MongoDB, Redis, Content Safety, FCM) |

Contrato único de error:
```json
{
  "correlationId": "string",
  "status": 400,
  "code": "VALIDATION_ERROR",
  "message": "Descripción para el desarrollador",
  "details": []
}
```

---

## 15. Pruebas — niveles mínimos requeridos

1. **Unitarias** — Lógica de negocio y validaciones en Services sin dependencias externas (mocks).
2. **Integración** — Endpoints con MongoDB en testcontainers; Redis mock o testcontainer.
3. **Seguridad** — Al menos: token inválido rechazado, rol incorrecto rechazado, recurso ajeno rechazado, rate limit activo, revocación en Redis aplicada.
4. **Media/IA** — Presigned generada solo por backend, alcance mínimo, moderación antes de publicar, rechazo de contenido no seguro.
5. **Notificaciones** — Envío FCM con SDK mockeado, depuración de tokens inválidos, idempotencia.
6. **Aceptación** — Escenarios Given/When/Then derivados de cada ficha de endpoint en `spec.md`.

Ninguna tarea se marca completada sin pruebas ejecutadas.

---

## 16. Decisiones: resueltas y abiertas

### 16.1 Resueltas

| ID | Decisión | Resolución |
|---|---|---|
| DEC-001 | ¿Carrito o compra directa? | **Resuelta**: no existe carrito (BR-001). |
| DEC-002 | ¿Requiere aprobación administrativa para activar vendedor? | **Resuelta en v2.2**: autoactivación tras completar los datos obligatorios del negocio, sin aprobación administrativa previa en el MVP (§ 12). |
| DEC-003 | Eliminación de cuenta | **Resuelta funcionalmente, 2026-11-22**: baja lógica `Deleted`, anonimización de perfil, conservación de pedidos/reseñas con identificador anonimizado, bloqueo por pedidos activos, productos del vendedor `Paused`, revocación Redis y deshabilitación server-side en Supabase. La implementación queda condicionada a elegir A/B, cerrar contratos/consistencia y reconciliar la excepción `Paused` con BR-011. |
| DEC-004 | Comparación de opciones entre vendedores | **Revisada**: buscar/filtrar productos propios de distintos vendedores; sin producto maestro compartido ni ofertas asociadas a él (BR-005, BR-006). |
| DEC-005 | Historial de chat temporal | **Resuelta funcionalmente**: conservar durante pedido en curso; eliminar dentro de tres días de completarse. Pendiente diseño de almacenamiento, disparador y purga. |
| DEC-006 | Patrón de despliegue | **Resuelta**: Azure con Load Balancer, IaC en Terraform e instancias stateless (§ 9). |
| DEC-007 | Cómputo final en Azure | **Resuelta**: Azure App Service como entorno de cómputo oficial (§ 2, § 9). |
| DEC-008 | Método de pago | **Resuelta**: efectivo presencial únicamente (BR-003). |
| DEC-009 | Menús y horarios | **Resuelta**: eliminados del alcance (BR-004). |
| DEC-010 | Moderación de imágenes | **Resuelta**: Amazon Rekognition previa a publicación (§ 7). |
| DEC-011 | Canal de notificaciones push | **Resuelta**: FCM Admin SDK exclusivamente (§ 8). |
| DEC-018 | Nube y cómputo: cambio Azure → AWS | **Resuelta en v2.4**: nube única Amazon AWS (`us-east-2`); una EC2 t3.micro + EIP; 2 réplicas Docker Compose detrás de Nginx dentro de la instancia para cumplir «dos instancias» del PDF académico a costo $0; S3 privado + presigned; Redis como contenedor Compose sin ElastiCache; Amazon Rekognition como servicio de moderación. Motivado por `docs/decisiones-pendientes-fase-02.md` DF02-11 (viabilidad de costo cero no demostrada en Azure). Decidido por el equipo UTTT-GO (propietario de producto), 2026-11-06. |
| DEC-019 | Identidad del vendedor, retirada de API-016, ficha de lectura propia y alcance del Sprint 1 de la fase 03 | **Resuelta en v2.5** (propietario de producto, 2026-11-08): (a) **API-016** (`GET /api/v1/products/{productId}/offers`) **no se implementa ni se redirige**; su función queda cubierta por la búsqueda/filtros de API-011 y el inventario Excel de 42 fichas no se modifica; (b) **identidad del vendedor**: `sellers._id` es un `ObjectId` propio, `sellers.ownerUserId` referencia `users._id` con índice único y `users.sellerId` guarda la referencia inversa; el `sellerId` publicado por la API es `sellers._id` y el rol `Seller` lo asigna el backend al perfil local (BR-009, DEC-002); (c) **ficha nueva aprobada** `GET /api/v1/sellers/me` para que el cliente móvil lea su propia activación, sin datos de contacto; (d) **alcance del Sprint 1**: solo autoactivación y perfil de negocio, sin `products`/`categories`, sin imágenes (Media en fase 05 con su propio `spec.md`), sin carrito, total, pedidos, Reviews, push ni chat; la eliminación de producto queda como baja lógica en el Sprint 2 y la de cuenta sigue coordinada con DEC-003. Contratos completos en `specs/phase-03-catalog-offers/spec.md` v2.1. |
| DEC-020 | Cierre de la exposición de la instancia EC2 y del control de costo | **Resuelta en v2.6** (equipo UTTT-GO, 2026-11-11): (a) **el puerto 22 permanece cerrado** y la administración/despliegue se hace por **AWS Systems Manager** (`aws ssm send-command` sobre el documento SSM `utttgo-<env>-deploy`, declarado en Terraform), sin llaves SSH ni sesiones SSH; (b) el **Security Group expone solo 80/443**; (c) **Budget** `utttgo-<env>-zero-cost-guard` con suscriptor institucional, `prevent_destroy` y correo externo; (d) **CORS de S3 estricto**. La autenticación key-based descrita originalmente queda como fallback temporal; DEC-023 prepara su sustitución por OIDC. |
| DEC-021 | Publicación de logs de contenedores en CloudWatch Logs | **Resuelta en v2.6** (equipo UTTT-GO, 2026-11-11): la salida de `api`, `nginx` y `redis` se publica en el grupo `/utttgo/api/<env>` con el **driver nativo `awslogs` de Docker** y el Instance Profile de la instancia (IMDSv2, sin access keys en la imagen ni en el Compose). Se descartó el CloudWatch Agent porque la URL oficial del paquete `.deb` no era resoluble desde la instancia y porque el driver nativo no requiere un agente instalado; en la EC2 `docker compose logs` deja de estar disponible y el comando operativo pasa a ser `aws logs tail /utttgo/api/dev`. El desarrollo local conserva el driver `json-file` mediante `docker-compose.prod.yml` (override exclusivo de la EC2). |
| DEC-022 | Construcción y suministro firmado de la imagen en CI | **Resuelta en v2.7** (propietario de producto, 2026-11-18; endurecida en esta tarea): la imagen de la API se **construye en GitHub Actions**, se publica en **GHCR** solo con tags inmutables por SHA y SemVer, incluye provenance/SBOM de BuildKit y se firma con Cosign keyless. La EC2 despliega la referencia por digest (`ghcr.io/utttgo-2026/utttgo-api@sha256:...`) y **no** usa `latest`. No cambia nube, stack, contratos API ni reglas de negocio. |
| DEC-023 | Autenticación OIDC de GitHub Actions | **Preparada en v2.8** (autorización del propietario, 2026-12-02): Terraform declara el proveedor OIDC `token.actions.githubusercontent.com` y un rol limitado a `AWS-RunShellScript`, instancias con tags `Project`/`Environment`, `GetCommandInvocation`, `DescribeInstances` y lectura del log group. CD-1 usa `role-to-assume` desde la variable GitHub `AWS_DEPLOY_ROLE_ARN`; el usuario IAM con claves permanece como fallback hasta validación productiva. |
| DEC-024 | Renovación móvil y recuperación de contraseña | Excepción aprobada para Expo Go: Supabase emite las credenciales; Identity media login, refresh rotatorio de un uso y logout local/remoto de la familia móvil. Redis limita la sesión a 30 días absolutos y 7 de inactividad. Ver [ficha](../specs/bloque-2-funcionalidades/mobile-session-refresh/spec.md). Recuperación por enlace y verificación de correo siguen en Supabase. |
| DEC-025 | Segunda instancia EC2 de la API y Redis compartido | **Resuelta en v2.10** (propietario de producto, 2026-12-10): hasta dos EC2 en `us-east-2` (primaria `us-east-2b` con EIP, Nginx/TLS, Redis y 2 réplicas; secundaria `us-east-2a` con 1 réplica); Redis de la primaria con contraseña, publicado solo en IP privada y accesible solo desde el Security Group; CD-1 despliega primero la primaria y luego la secundaria por SSM con verificación `/health`. Instancia `t3.micro` por defecto para no recrear la primaria. Supera a DEC-018 en número de instancias y en costo $0. No modifica nube, stack, contratos API ni reglas de negocio. Aplicada y verificada el 2026-12-10 en `us-east-2` a solicitud del propietario: plan revisado (0 destrucciones), `.env` configurados por SSM y CD en verde (ver `PROJECT_STATUS.md` § 4.3). |

### 16.2 Detalles pendientes de diseño (sin reabrir decisiones funcionales)

| ID | Decisión | Estado |
|---|---|---|
| DEC-003 | Datos compartidos entre usuarios, operaciones activas, consistencia, reintentos y eliminación de identidad/activos | **Pendiente técnico de implementación**: la política fue aprobada en API-005; siguen abiertos el contrato Supabase A/B, los contratos dueños, la consistencia/idempotencia y la reconciliación `Paused`/BR-011. |
| DEC-005 | Almacenamiento, definición de pedido completado, cronograma y mecanismo verificable de purga | **Pendiente técnico**; no contradice BR-012. |
| API-011..015 | Fichas de lectura/escritura de productos, pausa/reactivación y parameters de búsqueda | **Pendiente de conciliación** (Sprint 2 de la fase 03); API-016 ya no bloquea el Sprint 1 por DEC-019. |
| API-019..022 | DTOs, `slug`, política de orden y desactivación/reactivación de categorías | **Pendiente de conciliación** (Sprint 2); la desactivación no borra productos del vendedor. |

---

## 17. Lo que este archivo NO autoriza hacer

- Escribir código de producción antes de que exista un `spec.md` aprobado para esa funcionalidad.
- Cambiar el stack, la nube o las reglas innegociables sin actualizar este `constitution.md` y los agentes afectados.
- Introducir carrito, menús, horarios, pasarelas de pago, storage alternativo o notificaciones fuera de FCM.
- Permitir que el cliente genere URLs presignadas o suba imágenes sin moderación previa.
- Agregar endpoints no listados en la especificación API sin crear primero su ficha.

## Nota de conciliación funcional (2026-11-03)

Las cinco decisiones confirmadas por el equipo sustituyen las premisas de producto canónico compartido, baja lógica como política final y chat indefinido. Esta revisión **no aprueba automáticamente** nuevos payloads, la retirada de API-016 ni una ruta de recuperación de contraseña. Se debe conciliar el inventario Excel antes de implementar contratos contradictorios.
**DEC-019 (v2.5, 2026-11-08) resuelve la retirada de API-016** dentro de la fase 03 sin modificar el Excel ni redirigir la ruta; el resto de esta nota sigue vigente para payloads y recuperación de contraseña.
- Comitear secretos, contraseñas, tokens, connection strings, access keys de AWS o service accounts.
- Crear recursos en la nube manualmente fuera de Terraform en staging/producción.

---

## 18. Registro de cambios

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-10-28 | Creación inicial |
| 2.0 | 2026-10-29 | .NET 10/C# 14 y monolito modular; Azure + Load Balancer + Terraform; MongoDB Atlas; reglas de negocio (sin carrito, efectivo presencial, sin menús/horarios, comparación de ofertas); SAS + Content Safety obligatorios; FCM Admin SDK; cierre de DEC-001/004/006; nuevas decisiones DEC-008 a DEC-011 |
| 2.1 | 2026-10-29 | Cierre de DEC-007: Azure App Service como entorno de cómputo oficial en Azure; actualización de § 2 y § 9 |
| 2.2 | 2026-11-02 | Ratificación del equipo de DEC-002: autoactivación de vendedor en el MVP al completar el perfil de negocio; actualización de § 12 y § 16. DEC-003 y DEC-005 siguen abiertas. |
| 2.3 | 2026-11-03 | Cinco decisiones funcionales confirmadas por el equipo: productos independientes por vendedor y búsqueda comparativa, eliminación de datos propios, chat temporal, recuperación por enlace y control de publicaciones. DEC-003/005 cerradas funcionalmente; implementación y contratos contradictorios pendientes. |
| 2.4 | 2026-11-06 | Cambio formal de nube Azure → Amazon AWS (DEC-018) para garantizar costo cero y requisito académico de escalabilidad: EC2 t3.micro única (`us-east-2`, Ubuntu 24.04) + EIP; 2 réplicas Docker Compose detrás de Nginx; S3 privado + URLs presignadas (sustituye SAS de Blob, BR-007); Redis como contenedor Compose (sin ElastiCache); moderación con Amazon Rekognition; Terraform en `infra/terraform` con proveedor AWS. Actualiza § 2, § 5, § 6, § 7, § 8, § 9, § 15, § 16 y § 17. |
| 2.5 | 2026-11-08 | DEC-019: retirada funcional de API-016 (no se implementa ni redirige; cubierta por API-011), identidad propia del vendedor (`sellers._id` + `ownerUserId` único + `users.sellerId`), ficha nueva `GET /api/v1/sellers/me` y alcance del Sprint 1 de la fase 03 (autoactivación y perfil de negocio, sin imágenes). Actualiza § 16.1, § 16.2 y la nota de conciliación. Sin cambios de nube, stack ni reglas de negocio. |
| 2.6 | 2026-11-11 | DEC-020 y DEC-021: cierre de la exposición de la EC2 (puerto 22 cerrado, despliegue CD-1 por AWS Systems Manager con documento SSM), usuario IAM de privilegio mínimo para CI en lugar de OIDC (bloqueado por SCP de la organización), Budget de costo con alerta institucional y `prevent_destroy`, CORS de S3 estricto (sin reglas por defecto) y publicación de logs de contenedores en CloudWatch Logs con el driver `awslogs` de Docker. Actualiza § 9, § 16.1 y § 18. Sin cambios de nube, stack, contratos API ni reglas de negocio. |
| 2.7 | 2026-11-18 | DEC-022: la imagen de la API se construye en GitHub Actions y se publica en GHCR con el tag del commit; la EC2 solo descarga y levanta contenedores (`pull` + `up -d --no-build`), con swap de 2 GB, `flock` de despliegue y `docker image prune` en la instancia. Motivo: el build de .NET en la t3.micro agotaba el tiempo del job de CD (run 44255395753 cancelado por timeout). Actualiza § 16.1. Sin cambios de nube, stack, contratos API ni reglas de negocio. |
| 2.8 | 2026-12-02 | DEC-023: preparación de OIDC de GitHub Actions para CD-1, trust policy por repositorio/rama/environment, permisos SSM mínimos y variable GitHub `AWS_DEPLOY_ROLE_ARN`; fallback IAM conservado hasta validación productiva. |
| 2.9 | 2026-12-02 | DEC-024: refresh y recuperación de contraseña delegados a Supabase Auth/SDK; no se añade endpoint backend sin ficha aprobada. |
| 2.10 | 2026-12-10 | DEC-025 aprobada: hasta dos EC2 de la API (primaria y secundaria), Redis compartido por IP privada con contraseña, SG limitado a sí mismo y CD por SSM en ambas. Actualiza encabezado, § 2 (Cómputo, Redis), § 9 y § 16. Supera a DEC-018 en número de instancias y en costo $0. Sin cambios de nube, stack, contratos API ni reglas de negocio. |

---

*Este documento es la fuente de verdad del proyecto backend. Cualquier conflicto entre un archivo subordinado y este constitution.md se resuelve a favor de este constitution.md hasta que sea actualizado explícitamente por el equipo.*
