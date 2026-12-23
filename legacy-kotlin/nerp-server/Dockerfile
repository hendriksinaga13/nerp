# =============================================================================
# NERP Enterprise Server — Production Multi-Stage Dockerfile (JDK 21 -> JRE 21)
# =============================================================================

FROM eclipse-temurin:21-jdk-jammy AS builder
WORKDIR /src

COPY gradlew settings.gradle.kts build.gradle.kts ./
COPY gradle ./gradle
COPY nerp-shared ./nerp-shared
COPY nerp-license ./nerp-license
COPY nerp-server ./nerp-server

RUN chmod +x gradlew && ./gradlew :nerp-server:installDist --no-daemon -x test

FROM eclipse-temurin:21-jre-jammy AS runtime

# Non-root enterprise runtime user + curl untuk HEALTHCHECK container
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl ca-certificates \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --system nerp && useradd --system --gid nerp --home-dir /opt/nerp nerp \
    && mkdir -p /opt/nerp /var/lib/nerp/backups \
    && chown -R nerp:nerp /opt/nerp /var/lib/nerp

WORKDIR /opt/nerp
COPY --from=builder --chown=nerp:nerp /src/nerp-server/build/install/nerp-server ./

ENV NERP_SERVER_HOST=0.0.0.0 \
    NERP_SERVER_PORT=8080 \
    NERP_BACKUP_DIR=/var/lib/nerp/backups \
    JAVA_OPTS="-XX:+UseG1GC -XX:MaxRAMPercentage=75.0"

USER nerp
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=25s --retries=5 \
    CMD curl -fsS http://127.0.0.1:8080/api/v1/system/health || exit 1

ENTRYPOINT ["/opt/nerp/bin/nerp-server"]
