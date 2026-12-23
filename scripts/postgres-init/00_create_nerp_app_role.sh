#!/bin/sh
set -eu

APP_USER="${NERP_DB_APP_USER:-nerp_app}"
APP_PASS="${NERP_DB_APP_PASSWORD:?NERP_DB_APP_PASSWORD is required for zero-touch PostgreSQL bootstrap}"

echo "[NERP-INIT] Creating non-superuser RLS-enforced role '${APP_USER}'..."
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<SQL
DO \$\$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '${APP_USER}') THEN
    EXECUTE format('CREATE ROLE %I LOGIN PASSWORD %L NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE', '${APP_USER}', '${APP_PASS}');
  END IF;
END
\$\$;
SQL
