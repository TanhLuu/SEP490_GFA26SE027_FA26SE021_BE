"""Apply only the user-approved catalog migration after a verified native backup."""
import argparse
import asyncio
import json
import os
import re
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

import asyncpg

ROOT = Path(__file__).resolve().parents[3]
MIGRATION = '20261022041330_AddCompanyCatalog'
PREVIOUS = '20261021110000_EnableTenantRowSecurity'
STAGE = 'initial'


async def main():
    global STAGE
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--approved', action='store_true')
    if not parser.parse_args().approved:
        parser.error('User SQL approval is required.')
    project = ROOT / 'services/b2b-networking-service/src/BizConnect.B2BNetworking.API/BizConnect.B2BNetworking.API.csproj'
    identifier = ET.parse(project).getroot().findtext('.//UserSecretsId')
    STAGE = 'read-runtime-configuration'
    values = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets' / identifier / 'secrets.json').read_text(encoding='utf-8-sig'))
    connection = values.get('ConnectionStrings:DefaultConnection') or values.get('ConnectionStrings', {}).get('DefaultConnection')
    fields = dict((key.strip().lower(), value.strip()) for key, value in (part.split('=', 1) for part in connection.split(';') if '=' in part))
    if fields['database'] != 'b2b_networking_db' or fields['host'] not in ('localhost', '127.0.0.1'):
        raise ValueError('Unexpected database; nothing applied.')
    STAGE = 'connect-service-role'
    db = await asyncpg.connect(host='127.0.0.1', port=int(fields.get('port', 5432)), database=fields['database'],
        user=fields['username'], password=fields['password'])
    try:
        STAGE = 'check-migration-checkpoint'
        if await db.fetchval('SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user'):
            raise ValueError('Migration must run as the service role.')
        if await db.fetchval('SELECT EXISTS(SELECT 1 FROM public."__EFMigrationsHistory" WHERE "MigrationId"=$1)', MIGRATION):
            print('Catalog migration already applied; no changes repeated.')
            return
        if await db.fetchval('SELECT max("MigrationId") FROM public."__EFMigrationsHistory"') != PREVIOUS:
            raise ValueError('Migration checkpoint changed; review required.')
        if await db.fetchval("SELECT to_regclass('public.\"CompanyCatalogItem\"')") is not None:
            raise ValueError('Unexpected pre-existing catalog table; review required.')
        sys.path.insert(0, str(ROOT / 'deploy/backup'))
        from backup import Backup
        output = ROOT / '.artifacts/codex-g3/pre-catalog-backup'
        backup = Backup(dict(host='/var/run/postgresql', port=5432, user='postgres', output_dir=str(output),
            databases=['b2b_networking_db'], tool_prefix=['docker', 'exec', '-i', '--user', 'postgres', 'postgres-pgvector'],
            keep_days=14, keep_minimum=3))
        STAGE = 'native-backup'
        existing = sorted((output / 'b2b_networking_db').glob('*.dump'))
        archive = existing[-1] if existing else backup.dump('b2b_networking_db')
        backup.verify(archive)
        STAGE = 'validate-reviewed-sql'
        sql = (Path(__file__).parent / 'PREVIEW.sql').read_text(encoding='utf-8-sig')
        if re.search(r'(?im)^\s*(DROP|TRUNCATE|UPDATE|DELETE)\b', sql):
            raise ValueError('SQL contains unapproved mutations.')
        await db.execute('SET search_path TO public')
        STAGE = 'execute-approved-sql'
        await db.execute(sql)
        STAGE = 'verify-applied-catalog'
        count = await db.fetchval('SELECT count(*) FROM public."CompanyCatalogItem"')
        owner = await db.fetchval("SELECT pg_get_userbyid(relowner) = current_user FROM pg_class WHERE oid='public.\"CompanyCatalogItem\"'::regclass")
        if count != 0 or owner is not True:
            raise ValueError('Post-migration catalog verification failed.')
        summary = dict(migration=MIGRATION, applied=True, database='b2b_networking_db', backup_verified=True,
            archive=str(archive.relative_to(ROOT)), new_catalog_rows=count, service_role_owner=True,
            old_business_rows_modified=False)
        (ROOT / '.artifacts/codex-g3/catalog-applied.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
        print(json.dumps(summary))
    finally:
        await db.close()


if __name__ == '__main__':
    try:
        asyncio.run(main())
    except Exception as error:
        print(json.dumps({'stage': STAGE, 'error_type': type(error).__name__, 'sqlstate': getattr(error, 'sqlstate', None)}))
        raise SystemExit('Catalog migration stopped; raw database/credential details withheld. Inspect checkpoint before retry.') from None
