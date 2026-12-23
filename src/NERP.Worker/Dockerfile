# syntax=docker/dockerfile:1
# NERP Enterprise V3 — NERP.Worker Production Multi-Stage Dockerfile (.NET 8 LTS)

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props NERP.sln ./
COPY src/ ./src/

RUN dotnet restore src/NERP.Worker/NERP.Worker.csproj && \
    dotnet publish src/NERP.Worker/NERP.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS runtime
WORKDIR /app

RUN useradd --create-home --shell /usr/sbin/nologin nerp

COPY --from=build /app/publish ./
RUN chown -R nerp:nerp /app

USER nerp
ENTRYPOINT ["dotnet", "NERP.Worker.dll"]
