"""Read-only preview for Claude's A3 migrations in public and existing READY schemas."""
import json
from pathlib import Path
import re
import sys
import uuid

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).parent
sys.path.insert(0, str(ROOT / 'tools/development/g2-rls'))
from apply_approved import DockerAdmin


def main():
    db = DockerAdmin('company_membership_db')
    rows = json.loads(db.run("SELECT coalesce(json_agg(q),'[]') FROM (SELECT tenant_id,schema_name FROM public.membership_tenant_schemas WHERE status='READY' ORDER BY tenant_id) q"))
    if not rows:
        raise ValueError('No existing READY schemas to review.')
    def contents(name):
        return (HERE / name).read_text(encoding='utf-8-sig').replace('START TRANSACTION;', '').replace('COMMIT;', '').strip()
    parts = ['BEGIN;', '-- Company public: baseline Shared, new tenants, row-security policy.', 'SET LOCAL search_path TO public;', contents('PUBLIC.sql')]
    for row in rows:
        tenant = str(uuid.UUID(row['tenant_id']))
        schema = row['schema_name']
        if not re.fullmatch('t_[a-f0-9]{32}', schema) or schema != 't_' + uuid.UUID(tenant).hex:
            raise ValueError('Unexpected tenant schema name.')
        previous = db.run(f'SELECT max("MigrationId") FROM "{schema}"."__EFMigrationsHistory"')
        if previous != '20261022010450_ProtectPersonalData':
            raise ValueError('Association migration checkpoint changed.')
        parts += [f'-- Existing association {tenant}', f'SET LOCAL search_path TO "{schema}", public;', contents('ASSOCIATION-TEMPLATE.sql'),
            'UPDATE public.membership_tenant_schemas SET applied_migrations = '
            f'(SELECT count(*) FROM "{schema}"."__EFMigrationsHistory"), updated_at = now() '
            f"WHERE tenant_id = '{tenant}'::uuid AND schema_name = '{schema}' AND status = 'READY';"]
    parts += ['COMMIT;']
    (HERE / 'PREVIEW.sql').write_text('\n\n'.join(parts) + '\n', encoding='utf-8')
    (HERE / 'preview-targets.json').write_text(json.dumps(rows, indent=2), encoding='utf-8')
    print(json.dumps({'read_only': True, 'database': 'company_membership_db', 'association_schemas': len(rows), 'preview': str(HERE / 'PREVIEW.sql')}))


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        raise SystemExit('Preview stopped (' + type(error).__name__ + '); no credentials or row data printed.') from None
