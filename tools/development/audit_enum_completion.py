"""Read-only application checks for the reviewed migration bundle. No data dump or writes."""
from pathlib import Path
import json, re, subprocess

ROOT = Path(__file__).resolve().parents[2]
BUNDLE = ROOT / 'tools/development/enum-completion-20261027'
OUT = ROOT / '.artifacts/enum-completion-20261027'


def query(db, sql):
    result = subprocess.run(['docker', 'exec', '-i', '-e',
        'PGOPTIONS=-c default_transaction_read_only=on -c statement_timeout=15000',
        'postgres-pgvector', 'psql', '-XqAt', '-U', 'postgres', '-d', db, '-v', 'ON_ERROR_STOP=1'],
        input=sql.encode(), capture_output=True, check=True)
    return json.loads(result.stdout)


def quote(value):
    return '"' + value.replace('"', '""') + '"'


report = {'checks': [], 'histories': [], 'unexpected': []}
manifest = json.loads((BUNDLE / 'manifest.json').read_text())
pattern = re.compile(r'ALTER TABLE\s+([\w".]+)\s+ADD CONSTRAINT\s+"?\w+"?\s+CHECK\s*\(([^;]+)\);')
values_pattern = re.compile(r'("?\w+"?)\s+IN\s*\(([^)]+)\)', re.I)
for item in manifest:
    db, schema = item['database'], item['schema']
    history = query(db, f'''SELECT coalesce(json_agg("MigrationId" ORDER BY "MigrationId"),'[]') FROM {quote(schema)}."__EFMigrationsHistory"''')
    report['histories'].append(dict(database=db, schema=schema, head=history[-1], unchanged=history[-1] == item['from']))
    sql = (BUNDLE / item['file']).read_text(encoding='utf-8-sig')
    for table, check in pattern.findall(sql):
        # Notification topic_code is populated from the old topic FK by the pending migration;
        # its full join-based audit is recorded separately in additional-check-values.json.
        if 'topic_code' in check:
            continue
        target = '.'.join([quote(schema), quote(table.split('.')[-1].strip('"'))])
        for column, literals in values_pattern.findall(check):
            allowed = re.findall(r"'([^']*)'", literals)
            if not allowed:
                continue
            rows = query(db, f"SELECT coalesce(json_agg(t),'[]') FROM (SELECT {column} value,count(*) rows FROM {target} GROUP BY 1) t")
            unexpected = [r for r in rows if r['value'] is not None and r['value'] not in allowed]
            approved = table.strip('"') == 'support_messages' and column.strip('"') == 'kind'
            if approved:
                unexpected = [r for r in unexpected if r['value'] not in ('LEGACY_ACCESS', 'LEGACY_METADATA')]
            result = dict(database=db, schema=schema, table=table, column=column, allowed=allowed, values=rows, unexpected=unexpected)
            report['checks'].append(result)
            report['unexpected'].extend(unexpected)

before = json.loads((OUT / 'application-migrations-before.json').read_text())
report['public_history_equal'] = {}
for db, old in before.items():
    current = query(db, '''SELECT coalesce(json_agg("MigrationId" ORDER BY "MigrationId"),'[]') FROM public."__EFMigrationsHistory"''')
    report['public_history_equal'][db] = current == old['history']

report['legacy_support_rows'] = query('platform_tenant_db', "SELECT count(*) FROM public.support_messages WHERE kind IN ('LEGACY_ACCESS','LEGACY_METADATA')")
report['legacy_support_attachments'] = query('platform_tenant_db', "SELECT count(*) FROM public.support_attachments a JOIN public.support_messages m ON m.message_id=a.message_id WHERE m.kind IN ('LEGACY_ACCESS','LEGACY_METADATA')")
topic_sql = (BUNDLE / 'notification-public.sql').read_text(encoding='utf-8-sig')
allowed_topics = set(re.findall(r"'([A-Z][A-Z0-9_]+)'", re.search(r"topic_code IN \(([^)]+)\)", topic_sql).group(1)))
notification_schemas = ['public'] + query('notification_db', "SELECT coalesce(json_agg(schema_name ORDER BY schema_name),'[]') FROM public.notification_tenant_schemas WHERE status='READY'")
report['notification_topics'] = []
report['approved_demo_cleanup_counts'] = []
for schema in notification_schemas:
    assert schema == 'public' or re.fullmatch(r't_[0-9a-f]{32}', schema)
    tables = ['notification', 'notification_template', 'notification_preference'] if schema == 'public' else ['notification']
    for table in tables:
        rows = query('notification_db', f"SELECT coalesce(json_agg(x),'[]') FROM (SELECT t.code value,count(*) rows FROM {quote(schema)}.{quote(table)} n JOIN public.notification_topic t USING(notification_topic_id) GROUP BY 1) x")
        unknown = [r for r in rows if r['value'] not in allowed_topics and r['value'] != 'DEMO_COMMUNITY_ACTIVITY']
        report['notification_topics'].append(dict(schema=schema, table=table, values=rows, unexpected=unknown))
        report['unexpected'].extend(unknown)
    for table, joins in [
        ('notification', 'JOIN public.notification_topic t USING(notification_topic_id)'),
        ('notification_recipient', f'JOIN {quote(schema)}.notification n USING(notification_id) JOIN public.notification_topic t USING(notification_topic_id)'),
        ('delivery_attempt', f'JOIN {quote(schema)}.notification_recipient r USING(notification_recipient_id) JOIN {quote(schema)}.notification n USING(notification_id) JOIN public.notification_topic t USING(notification_topic_id)')]:
        count = query('notification_db', f"SELECT count(*) FROM {quote(schema)}.{quote(table)} x {joins} WHERE t.code='DEMO_COMMUNITY_ACTIVITY'")
        report['approved_demo_cleanup_counts'].append(dict(schema=schema, table=table, rows=count))
for table, joins in [
    ('notification_template', 'JOIN public.notification_topic t USING(notification_topic_id)'),
    ('notification_preference', 'JOIN public.notification_topic t USING(notification_topic_id)'),
    ('notification_template_version', 'JOIN public.notification_template p USING(notification_template_id) JOIN public.notification_topic t USING(notification_topic_id)')]:
    count = query('notification_db', f"SELECT count(*) FROM public.{quote(table)} x {joins} WHERE t.code='DEMO_COMMUNITY_ACTIVITY'")
    report['approved_demo_cleanup_counts'].append(dict(schema='public', table=table, rows=count))
report['application_content_columns'] = {}
for db, tables in [('platform_tenant_db', ['tenant_change_attachments', 'support_attachments']), ('community_event_db', ['article_files'])]:
    for table in tables:
        report['application_content_columns'][db + '/' + table] = query(db, f"SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name='{table}' AND column_name='content'")
(OUT / 'application-audit-final.json').write_text(json.dumps(report, indent=2), encoding='utf8')
assert not report['unexpected'], 'Unexpected enum values; stop before migration'
assert all(x['unchanged'] for x in report['histories']), 'Application migration heads changed'
assert all(report['public_history_equal'].values()), 'Application migration history changed'
print('Read-only audit passed:', len(report['checks']), 'enum checks;', len(report['histories']), 'schema histories unchanged; legacy support rows:', report['legacy_support_rows'])
