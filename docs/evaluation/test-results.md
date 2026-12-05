# Resultados de pruebas

Fecha de ejecución: 2026-12-02

Build previo: `dotnet build UTTTGO.Backend.slnx -c Release --no-restore` 
(0 errores, 0 advertencias).

| Suite | Comando | Resultado |
|---|---|---:|
| Unitarias | `dotnet test tests/UtttGo.UnitTests/UtttGo.UnitTests.csproj -c Release --no-build` | 434/434 |
| Integración | `dotnet test tests/UtttGo.IntegrationTests/UtttGo.IntegrationTests.csproj -c Release --no-build` | 320/320 |
| Seguridad | `dotnet test tests/UtttGo.SecurityTests/UtttGo.SecurityTests.csproj -c Release --no-build` | 193/193 |

Las pruebas E2E de Media usan MongoDB, Redis y LocalStack S3 mediante
Testcontainers. El flujo dedicado de device tokens usa MongoDB y Redis mediante
Testcontainers; no requiere S3.

## API-041/API-042

Fecha de ejecución: 2026-12-02

| Suite | Comando | Resultado |
|---|---|---:|
| Unitarias | `dotnet test tests/UtttGo.UnitTests/UtttGo.UnitTests.csproj -c Release --no-build` | 437/437 |
| Integración | `dotnet test tests/UtttGo.IntegrationTests/UtttGo.IntegrationTests.csproj -c Release --no-build` | 324/324 |
| Seguridad | `dotnet test tests/UtttGo.SecurityTests/UtttGo.SecurityTests.csproj -c Release --no-build` | 198/198 |

El snapshot OpenAPI se regeneró mediante `UTTTGO_WRITE_OPENAPI_SNAPSHOT=1`
antes de repetir la suite de integración.

## Purga TTL de Chat

Fecha de ejecución: 2026-12-02

| Verificación | Comando | Resultado |
|---|---|---:|
| Build Release | `dotnet build UTTTGO.Backend.slnx -c Release --no-restore` | 0 errores, 0 advertencias |
| Índice TTL | `dotnet test tests/UtttGo.IntegrationTests/UtttGo.IntegrationTests.csproj -c Release --no-restore --filter FullyQualifiedName~ChatMongoIndexesIntegrationTests` | 1/1 |
| Unitarias | `dotnet test tests/UtttGo.UnitTests/UtttGo.UnitTests.csproj -c Release --no-build` | 437/437 |
| Integración | `dotnet test tests/UtttGo.IntegrationTests/UtttGo.IntegrationTests.csproj -c Release --no-build` | 325/325 |
| Seguridad | `dotnet test tests/UtttGo.SecurityTests/UtttGo.SecurityTests.csproj -c Release --no-build` | 198/198 |

La prueba `ChatMongoIndexesIntegrationTests` inspecciona `listIndexes` en MongoDB
Testcontainers y verifica `createdAt` ascendente y `expireAfterSeconds=259200`.
