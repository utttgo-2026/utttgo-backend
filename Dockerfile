# tag: 10.0
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:cf3f65c82e25016f002204a1940137934f5a368b4fa7084b6b744b08a4832eff AS build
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
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:446dbac5f41166b69462c29c109999b5bfc893993c4fe112cfe4a25e953272c5 AS runtime
WORKDIR /app
# Trivy CVE-2026-136270 (HIGH, fixed in 2.39-0ubuntu8.13): upgrade only the glibc packages
# that the base image ships with the vulnerable version.
RUN apt-get update \
    && apt-get install -y --only-upgrade --no-install-recommends libc6 libc-bin \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_gcServer=0

EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "UTTTGO.Api.dll"]
