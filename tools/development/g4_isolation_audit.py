"""G4-1 isolation audit (read-only): every table that carries a tenant column must be isolated.

A table passes when it lives in an association schema (t_<hex>) or has ENABLE + FORCE row level
security with at least one policy. Association schemas of one database must also hold the same
tables, so a migration that reached only some associations is reported. Only catalog metadata is
read; no row data is printed. Runs psql inside the local PostgreSQL container.

    python tools/development/g4_isolation_audit.py [--container postgres-pgvector]
"""
import argparse
import subprocess
import sys

DATABASES = ("community_event_db", "company_membership_db", "ai_db", "notification_db", "b2b_networking_db",
             "billing_payment_db", "platform_tenant_db", "insights_audit_db", "iam_db")
# Registries map tenants to schemas; they are platform metadata, not association data.
REGISTRIES = {"community_tenant_schemas", "membership_tenant_schemas", "ai_tenant_schemas", "notification_tenant_schemas"}

TABLES = """
SELECT n.nspname, c.relname, c.relrowsecurity, c.relforcerowsecurity,
       (SELECT count(*) FROM pg_policy p WHERE p.polrelid = c.oid),
       EXISTS (SELECT 1 FROM pg_attribute a WHERE a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
               AND a.attname IN ('tenant_id', 'TenantId'))
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE c.relkind IN ('r', 'p') AND (n.nspname = 'public' OR n.nspname ~ '^t_[0-9a-f]{32}$')
ORDER BY 1, 2
"""


def psql(container, database, sql):
    done = subprocess.run(["docker", "exec", container, "psql", "-U", "postgres", "-d", database, "-AtF", "|", "-c", sql],
                          capture_output=True, text=True, encoding="utf-8")
    if done.returncode != 0:
        raise RuntimeError(f"{database}: không đọc được catalog")
    return [line.split("|") for line in done.stdout.splitlines() if line]


def audit(container):
    problems, summary = [], []
    for database in DATABASES:
        rows = psql(container, database, TABLES)
        schemas = {}
        tenant_tables = rls_tables = 0
        for schema, table, rls, force, policies, has_tenant in rows:
            if schema != "public":
                schemas.setdefault(schema, set()).add(table)
            if has_tenant != "t" or table in REGISTRIES:
                continue
            tenant_tables += 1
            isolated_by_rls = rls == "t" and force == "t" and int(policies) > 0
            rls_tables += isolated_by_rls
            if not isolated_by_rls and not schema.startswith("t_"):
                problems.append(f"{database}: {schema}.{table} có cột tenant nhưng không có FORCE RLS + policy")
        if schemas:
            union = set().union(*schemas.values())
            for schema, tables in sorted(schemas.items()):
                if missing := sorted(union - tables):
                    problems.append(f"{database}: {schema} thiếu {len(missing)} bảng so với schema hiệp hội khác: {', '.join(missing)}")
        summary.append(f"{database}: {len(schemas)} schema hiệp hội, {tenant_tables} bảng có cột tenant, {rls_tables} bảng FORCE RLS")
    return summary, problems


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--container", default="postgres-pgvector")
    summary, problems = audit(parser.parse_args().container)
    print("\n".join(summary))
    print("\n".join(f"THIẾU {p}" for p in problems) if problems else "ĐẠT: mọi bảng có cột tenant đều được cô lập")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
