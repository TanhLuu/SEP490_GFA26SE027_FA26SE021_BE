"""Read-only native backup plus opt-in restore to the named existing scratch DB.

Only uses an existing PostgreSQL container through docker exec. No lifecycle SQL.
"""
import argparse
import json
from pathlib import Path
from backup import Backup,SCRATCH


def counts(backup,database):
    tables=json.loads(backup.query(database,"SELECT COALESCE(json_agg(json_build_array(n.nspname,c.relname)),'[]') FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname NOT IN ('pg_catalog','information_schema') AND n.nspname NOT LIKE 'pg_toast%' AND c.relkind='r'"))
    def quoted(value):return '"'+value.replace('"','""')+'"'
    return {(schema,table):int(backup.query(database,'SELECT count(*) FROM '+quoted(schema)+'.'+quoted(table)))
        for schema,table in tables}


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--output',required=True)
    parser.add_argument('--container',required=True)
    parser.add_argument('--restore-target')
    args=parser.parse_args()
    if args.restore_target and not SCRATCH.fullmatch(args.restore_target):parser.error('Invalid scratch target.')
    root=Path(args.output).resolve();root.mkdir(parents=True,exist_ok=True)
    databases=['iam_db','platform_tenant_db','company_membership_db','community_event_db','b2b_networking_db',
        'billing_payment_db','notification_db','insights_audit_db','ai_db']
    backup=Backup(dict(host='/var/run/postgresql',port=5432,user='postgres',output_dir=str(root),databases=databases,
        tool_prefix=['docker','exec','-i','--user','postgres',args.container],keep_days=14,keep_minimum=3))
    result={'databases':[],'restore':'NOT_RUN'}
    archives={}
    for database in databases:
        archives[database]=backup.dump(database)
        result['databases'].append({'database':database,'archive_verified':True,'bytes':archives[database].stat().st_size})
        print(database+': archive verified (no contents or digest printed).',flush=True)
    if args.restore_target:
        source='community_event_db';target=args.restore_target
        before=counts(backup,source)
        backup.restore(archives[source],target,target,plan_file=root/'restore-preview-private.sql')
        state=backup.restore(archives[source],target,target,apply=True)
        after=counts(backup,target)
        if before!=after:raise RuntimeError('Restored row counts do not match source; stop, do not modify source.')
        result.update(restore=state,source=source,target=target,table_count=len(after),row_counts_match=True)
        print('Restore into confirmed scratch complete; exact per-table counts match.',flush=True)
    (root/'verification-summary.json').write_text(json.dumps(result,indent=2),encoding='utf8')


if __name__=='__main__':main()
