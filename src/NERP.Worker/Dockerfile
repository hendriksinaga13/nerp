# syntax=docker/dockerfile:1
# NERP Enterprise V3 — NERP.Worker Production Multi-Stage Dockerfile (.NET 8 LTS)
# Uses aspnet:8.0 runtime because NERP.Worker references Microsoft.AspNetCore.App (BUG-P0-38).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props NERP.sln ./
COPY src/ ./src/

RUN dotnet restore src/NERP.Worker/NERP.Worker.csproj && \
    dotnet publish src/NERP.Worker/NERP.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN useradd --create-home --shell /usr/sbin/nologin nerp

COPY --from=build /app/publish ./
RUN chown -R nerp:nerp /app

USER nerp
ENV DOTNET_ENVIRONMENT=Production
ENTRYPOINT ["dotnet", "NERP.Worker.dll"]
