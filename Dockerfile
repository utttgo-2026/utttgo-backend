# tag: 10.0
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:046c6df62a10abcd536338aeefa0aba0faa63d028f35250e50ef62feb2a034db AS build
WORKDIR /src

COPY src/UTTTGO.Api/UTTTGO.Api.csproj src/UTTTGO.Api/UTTTGO.Api.csproj
RUN dotnet restore src/UTTTGO.Api/UTTTGO.Api.csproj

COPY src/UTTTGO.Api/ src/UTTTGO.Api/
RUN dotnet publish src/UTTTGO.Api/UTTTGO.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# tag: 10.0
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:8f53668f73aeeaa7a97b2306c11c982889bbb9e2f30f2054e791ebc42658aa1c AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_gcServer=0

EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "UTTTGO.Api.dll"]
