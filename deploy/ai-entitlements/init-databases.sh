#!/bin/sh
# Development-only, fresh targeted cluster. Production provisions roles externally.
set -eu
psql --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" --set ON_ERROR_STOP=1 <<'SQL'
\getenv platform_password PLATFORM_TENANT_DB_PASSWORD
\getenv ai_password AI_DB_PASSWORD
CREATE ROLE platform_tenant_user LOGIN PASSWORD :'platform_password';
CREATE DATABASE platform_tenant_db OWNER platform_tenant_user;
CREATE ROLE ai_user LOGIN PASSWORD :'ai_password';
CREATE DATABASE ai_db OWNER ai_user;
SQL
