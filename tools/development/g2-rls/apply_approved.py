"""Apply user-reviewed G2 RLS to one fixed local service. Never outputs secrets.

Requires --approved; application restart is a separate, recorded operation.
"""
import argparse
import asyncio
import json
import os
from pathlib import Path
import re
import secrets
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

import asyncpg

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
MIGRATION = '20261021210000_EnableTenantRowSecurity'
SERVICES = {
    'billing-payment': ('BillingPayment', 'billing_payment_db', 'billing_payment_user'),
    'notification': ('Notification', 'notification_db', 'notification_user'),
    'insights-audit': ('InsightsAudit', 'insights_audit_db', 'insights_audit_user'),
    'iam': ('IAM', 'iam_db', 'iam_user'),
    'platform-tenant': ('PlatformTenant', 'platform_tenant_db', 'platform_tenant_user'),
}


def write_private(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    if path.is_symlink() or any(p.is_symlink() or p.is_junction() for p in path.parents):
        raise RuntimeError('Unsafe runtime path; stopped.')
    fd, temporary = tempfile.mkstemp(dir=path.parent, prefix='.g2-')
    try:
        with os.fdopen(fd, 'w', encoding='utf8') as stream:
            json.dump(data, stream, ensure_ascii=False, indent=2)
        Path(temporary).chmod(0o600); os.replace(temporary, path)
    finally:
        if Path(temporary).exists(): Path(temporary).unlink()


class DockerAdmin:
    """Existing container's local postgres socket; no reliance on stale container env passwords."""
    def __init__(self, database): self.database = database; self.pending = None
    def run(self, sql):
        result = subprocess.run(['docker', 'exec', '-i', '--user', 'postgres', 'postgres-pgvector',
            'psql', '-X', '-q', '-U', 'postgres', '-d', self.database, '-t', '-A', '-v', 'ON_ERROR_STOP=1'],
            input=sql, capture_output=True, text=True, timeout=60)
        if result.returncode: raise RuntimeError('Approved SQL transaction failed; raw SQL diagnostics withheld.')
        return result.stdout.strip()
    @staticmethod
    def parameters(sql, parameters):
        for index in range(len(parameters), 0, -1):
            sql = sql.replace('$' + str(index), "'" + str(parameters[index - 1]).replace("'", "''") + "'")
        return sql
    async def execute(self, sql, *parameters):
        sql = self.parameters(sql, parameters)
        if self.pending is not None: self.pending.append(sql)
        else: self.run(sql)
    async def fetchval(self, sql, *parameters):
        raw = self.run('SELECT row_to_json(q) FROM (' + self.parameters(sql, parameters) + ') q;')
        return next(iter(json.loads(raw).values())) if raw else None
    async def fetch(self, sql): return json.loads(self.run("SELECT coalesce(json_agg(q),'[]') FROM (" + sql + ') q;'))
    def transaction(self): return self
    async def __aenter__(self): self.pending = []; return self
    async def __aexit__(self, kind, value, trace):
        statements = self.pending; self.pending = None
        if kind is None: self.run('BEGIN;\n' + ';\n'.join(statements) + ';\nCOMMIT;')
    async def close(self): pass


async def apply(service):
    name, database, role = SERVICES[service]
    result_file = ROOT / f'.artifacts/codex-g2/role-{service}-result.json'
    if result_file.exists(): raise RuntimeError('Completed service will not be rotated again; inspect its result first.')
    backup_root = ROOT / f'.artifacts/codex-g2/pre-rls-backups/{database}'
    sys.path.insert(0, str(ROOT / 'deploy/backup'))
    from backup import Backup
    verifier = Backup(dict(host='/var/run/postgresql', user='postgres', output_dir=str(backup_root.parent), databases=[database],
        tool_prefix=['docker', 'exec', '-i', '--user', 'postgres', 'postgres-pgvector']))
    archives = sorted(backup_root.glob('*.dump'))
    if not archives: raise RuntimeError('Verified pre-migration backup required.')
    verifier.verify(archives[-1])
    project = ROOT / f'services/{service}-service/src/BizConnect.{name}.API/BizConnect.{name}.API.csproj'
    secret_id = ET.parse(project).getroot().findtext('.//UserSecretsId')
    if not secret_id or not re.fullmatch(r'[a-zA-Z0-9._-]+', secret_id): raise RuntimeError('Missing safe UserSecretsId.')
    secret_path = Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets' / secret_id / 'secrets.json'
    before = json.loads(secret_path.read_text(encoding='utf-8-sig')) if secret_path.exists() else {}
    recovery = Path(os.environ['LOCALAPPDATA']) / 'BizConnect/G2RlsRollback' / service
    if (recovery / 'secrets-before.json').exists():
        if json.loads((recovery / 'secrets-before.json').read_text(encoding='utf8')) != before:
            raise RuntimeError('Runtime changed since checkpoint; inspect before retrying.')
    else: write_private(recovery / 'secrets-before.json', before)
    connection = DockerAdmin(database)
    changed_secret = False
    try:
        if await connection.fetchval('SELECT current_database()') != database: raise RuntimeError('Database identity mismatch.')
        if await connection.fetchval('SELECT count(*) FROM public."__EFMigrationsHistory" WHERE "MigrationId"=$1', MIGRATION):
            raise RuntimeError('Migration already exists without this checkpoint; inspect rather than reapply.')
        ownership = [dict(row) for row in await connection.fetch("SELECT n.nspname,c.relname,c.relkind,pg_get_userbyid(c.relowner) owner FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind IN ('r','p','S','v','m','f')")]
        write_private(recovery / 'ownership-before.json', ownership)
        password = secrets.token_hex(32)
        configured = f'Host=localhost;Port=5432;Database={database};Username={role};Password={password};Include Error Detail=false'
        after = dict(before)
        if isinstance(after.get('ConnectionStrings'), dict):
            after['ConnectionStrings'] = {k: v for k, v in after['ConnectionStrings'].items() if k != 'DefaultConnection'}
        after['ConnectionStrings:DefaultConnection'] = configured
        async with connection.transaction():
            await connection.execute('SET LOCAL search_path=public')
            await connection.execute((HERE / service / 'role.sql').read_text())
            await connection.execute((HERE / service / 'up.sql').read_text())
            await connection.execute('INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ($1,$2)', MIGRATION, '8.0.11')
            # Hex-only generated password; never supplied by caller or printed.
            await connection.execute(f"ALTER ROLE {role} PASSWORD '{password}'")
            write_private(secret_path, after); changed_secret = True
        changed_secret = False
        service_connection = await asyncpg.connect(host='127.0.0.1', port=5432, user=role, password=password, database=database)
        try:
            privileged = await service_connection.fetchval('SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user')
            if privileged: raise RuntimeError('Service role unexpectedly bypasses RLS.')
            policies = await service_connection.fetchval("SELECT count(*) FROM pg_policies WHERE schemaname='public' AND policyname='bizconnect_tenant_isolation'")
            remaining = await service_connection.fetchval("SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind IN ('r','p') AND pg_get_userbyid(c.relowner)='postgres'")
            if remaining: raise RuntimeError('Postgres-owned application tables remain; inspect checkpoint.')
            result = dict(service=service, database=database, role=role, superuser=False, bypassrls=False,
                policy_tables=policies, migration=MIGRATION, backup_verified=True, credential_saved=True, restarted=False)
            write_private(result_file, result)
            print(json.dumps(result))
        finally: await service_connection.close()
    except Exception:
        if changed_secret: write_private(secret_path, before)
        raise
    finally: await connection.close()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--approved', action='store_true'); parser.add_argument('--service', choices=SERVICES, required=True)
    options = parser.parse_args()
    if not options.approved: parser.error('User approval of PREVIEW.sql required.')
    try: asyncio.run(apply(options.service))
    except Exception:
        raise SystemExit('G2 application stopped. Inspect private checkpoints; no raw driver error or credential printed.') from None
