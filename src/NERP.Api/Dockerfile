# syntax=docker/dockerfile:1
# NERP Enterprise V3 — NERP.Api Production Multi-Stage Dockerfile (.NET 8 LTS)

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props NERP.sln ./
COPY src/ ./src/

RUN dotnet restore src/NERP.Api/NERP.Api.csproj && \
    dotnet publish src/NERP.Api/NERP.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/* \
    && useradd --create-home --shell /usr/sbin/nologin nerp

COPY --from=build /app/publish ./
RUN chown -R nerp:nerp /app

USER nerp
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8080/ready || exit 1

ENTRYPOINT ["dotnet", "NERP.Api.dll"]
