"""Apply the reviewed A3 SQL atomically, after a verified Company database backup."""
import argparse
import asyncio
import json
import os
from pathlib import Path
import sys
import xml.etree.ElementTree as ET
import asyncpg

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).parent
STAGE = 'initial'


async def main():
    global STAGE
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--approved', action='store_true')
    if not parser.parse_args().approved:
        parser.error('Explicit user SQL approval is required.')
    project = ROOT / 'services/company-membership-service/src/BizConnect.CompanyMembership.API/BizConnect.CompanyMembership.API.csproj'
    identifier = ET.parse(project).getroot().findtext('.//UserSecretsId')
    secret = json.loads((Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets' / identifier / 'secrets.json').read_text(encoding='utf-8-sig'))
    connection = secret.get('ConnectionStrings:DefaultConnection') or secret.get('ConnectionStrings', {}).get('DefaultConnection')
    fields = dict((k.strip().lower(), v.strip()) for k, v in (part.split('=', 1) for part in connection.split(';') if '=' in part))
    if fields['database'] != 'company_membership_db' or fields['host'] not in ('localhost', '127.0.0.1'):
        raise ValueError('Unexpected application database.')
    STAGE = 'connect-service-role'
    db = await asyncpg.connect(host='127.0.0.1', port=int(fields.get('port', 5432)), database=fields['database'], user=fields['username'], password=fields['password'])
    try:
        STAGE = 'verify-approved-targets'
        if await db.fetchval('SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user'):
            raise ValueError('Expected the non-privileged service role.')
        expected = json.loads((HERE / 'preview-targets.json').read_text())
        actual = [dict(row) for row in await db.fetch("SELECT tenant_id::text, schema_name FROM public.membership_tenant_schemas WHERE status='READY' ORDER BY tenant_id")]
        if actual != expected:
            raise ValueError('READY schema list changed; SQL must be reviewed again.')
        all_targets = [('public', '20261022010432_ProtectPersonalData', '20261022041407_AddMembershipReminderPolicy')]
        all_targets += [(row['schema_name'], '20261022010450_ProtectPersonalData', '20261022041417_AddMembershipReminderPolicy') for row in expected]
        heads = [await db.fetchval(f'SELECT max("MigrationId") FROM "{schema}"."__EFMigrationsHistory"') for schema, _, _ in all_targets]
        if all(head == target for head, (_, _, target) in zip(heads, all_targets)):
            print('A3 migrations already applied; no changes repeated.')
            return
        if any(head != before for head, (_, before, _) in zip(heads, all_targets)):
            raise ValueError('Migration checkpoint changed or is partial; inspect before proceeding.')
        STAGE = 'verified-native-backup'
        sys.path.insert(0, str(ROOT / 'deploy/backup'))
        from backup import Backup
        output = ROOT / '.artifacts/codex-g3/pre-reminder-backup'
        backup = Backup(dict(host='/var/run/postgresql', port=5432, user='postgres', output_dir=str(output), databases=['company_membership_db'],
            tool_prefix=['docker', 'exec', '-i', '--user', 'postgres', 'postgres-pgvector'], keep_days=14, keep_minimum=3))
        archive = backup.dump('company_membership_db'); backup.verify(archive)
        STAGE = 'execute-reviewed-sql'
        sql = (HERE / 'PREVIEW.sql').read_text(encoding='utf-8')
        if 'tenant_renewal_notice_policies' in sql or 'DROP TABLE' in sql.upper() or 'TRUNCATE' in sql.upper():
            raise ValueError('Unexpected SQL outside approved A3 scope.')
        await db.execute(sql)
        STAGE = 'verify-security-and-history'
        for schema, _, target in all_targets:
            if await db.fetchval(f'SELECT max("MigrationId") FROM "{schema}"."__EFMigrationsHistory"') != target:
                raise ValueError('Migration history mismatch.')
            if await db.fetchval(f'SELECT count(*) FROM "{schema}"."MembershipReminderPolicy"') != 0:
                raise ValueError('Unexpected initial policy rows.')
            secure = await db.fetchval('''SELECT c.relrowsecurity AND c.relforcerowsecurity AND pg_get_userbyid(c.relowner)=current_user
                FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname=$1 AND c.relname='MembershipReminderPolicy' ''', schema)
            if secure is not True:
                raise ValueError('Missing service ownership or FORCE RLS.')
        summary = dict(applied=True, database='company_membership_db', association_schemas=len(expected), public_and_association_tables=len(all_targets),
            force_rls_verified=True, backup_verified=True, archive=str(archive.relative_to(ROOT)), platform_tables_created=0, membership_rows_modified=False)
        (ROOT / '.artifacts/codex-g3/reminder-applied.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
        print(json.dumps(summary))
    finally:
        await db.close()


if __name__ == '__main__':
    try:
        asyncio.run(main())
    except Exception as error:
        print(json.dumps(dict(stage=STAGE, error_type=type(error).__name__, sqlstate=getattr(error, 'sqlstate', None))))
        raise SystemExit('A3 migration stopped; no credentials or raw row values printed. Inspect checkpoint before retry.') from None
