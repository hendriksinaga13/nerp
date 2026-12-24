#!/bin/sh
set -eu

# NERP Enterprise V3 — SQL-Injection-Proof Least-Privilege Role Bootstrap (BUG-P0-41)
# Uses single-quoted SQL heredoc + psql -v variables + set_config + format('%I', '%L')
# so special characters in passwords can NEVER escape into SQL.

APP_USER="${NERP_DB_APP_USER:-nerp_app}"
APP_PASS="${NERP_DB_APP_PASSWORD:?NERP_DB_APP_PASSWORD is required for zero-touch PostgreSQL bootstrap}"

echo "[NERP-INIT] Creating non-superuser RLS-enforced role '${APP_USER}'..."
psql -v ON_ERROR_STOP=1 \
  -v app_user="$APP_USER" \
  -v app_pass="$APP_PASS" \
  --username "$POSTGRES_USER" \
  --dbname "$POSTGRES_DB" <<'SQL'
SELECT set_config('nerp.init_app_user', :'app_user', false);
SELECT set_config('nerp.init_app_pass', :'app_pass', false);
DO $$
DECLARE
  v_user TEXT := current_setting('nerp.init_app_user');
  v_pass TEXT := current_setting('nerp.init_app_pass');
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_user) THEN
    EXECUTE format('CREATE ROLE %I LOGIN PASSWORD %L NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE', v_user, v_pass);
  ELSE
    EXECUTE format('ALTER ROLE %I WITH LOGIN PASSWORD %L NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE', v_user, v_pass);
  END IF;
END
$$;
SQL
