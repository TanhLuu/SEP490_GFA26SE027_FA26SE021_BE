"""Test the approved CHECK on existing scratch PostgreSQL; optionally apply ONLY the ML migration.

No database/container creation, reset or credentials. Uses the existing local
PostgreSQL container's Unix-socket postgres identity. Never prints table contents.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess


def query(container, database, sql):
    result = subprocess.run(['docker','exec','-i','--user','postgres',container,'psql','-X','-At',
        '--dbname='+database,'--set=ON_ERROR_STOP=1'], input=sql, text=True, encoding='utf8', capture_output=True, timeout=90)
    if result.returncode:
        raise RuntimeError('PostgreSQL verification failed; diagnostics withheld to protect data.')
    return result.stdout.strip()


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--container',default='postgres-pgvector')
    parser.add_argument('--scratch',required=True)
    parser.add_argument('--migration',type=Path,required=True)
    parser.add_argument('--apply-approved',action='store_true')
    args=parser.parse_args()
    if not re.fullmatch(r'bizconnect_restore_[a-z0-9_]+',args.scratch):raise ValueError('Explicit scratch database required.')
    sql=args.migration.read_text(encoding='utf-8-sig')
    if re.search(r'\b(DROP|DELETE|TRUNCATE|UPDATE)\b',sql,re.I):raise ValueError('Not an additive ML migration.')
    alterations=re.findall(r'ALTER TABLE "EngagementRiskProjection" ADD (.*?);',sql,re.S)
    if len(alterations)!=4 or set(re.findall(r'ADD (ml_model_version|ml_status|risk_probability)\b',sql)) != {'ml_model_version','ml_status','risk_probability'}:
        raise ValueError('Expected exactly the three approved columns and CHECK.')
    check=re.search(r'ADD CONSTRAINT ck_engagement_ml_probability CHECK (.*);',sql).group(1)
    cases=[('NULL,NULL,NULL',True),('NULL,NULL,\'RULES_ONLY\'',True),('NULL,NULL,\'MODEL_UNAVAILABLE\'',True),
        ('0,\'model\',\'PREDICTED\'',True),('1,\'model\',\'DEMO_PREDICTED\'',True),
        ('-.01,\'model\',\'PREDICTED\'',False),('1.01,\'model\',\'PREDICTED\'',False),
        ('.5,NULL,\'PREDICTED\'',False),('.5,\'model\',NULL',False),('.5,\'\',\'PREDICTED\'',False),
        ('NULL,\'model\',\'PREDICTED\'',False),('.5,\'model\',\'RULES_ONLY\'',False)]
    test='BEGIN; CREATE TEMP TABLE ml_constraint_test(risk_probability numeric(9,8), ml_model_version varchar(128), ml_status varchar(32), CONSTRAINT ck_engagement_ml_probability CHECK '+check+');'
    for values,valid in cases:
        insert='INSERT INTO ml_constraint_test VALUES ('+values+');'
        test += insert if valid else "DO $$ BEGIN BEGIN "+insert+" RAISE EXCEPTION 'Invalid ML tuple accepted'; EXCEPTION WHEN check_violation THEN NULL; END; END $$;"
    test+='ROLLBACK;'
    query(args.container,args.scratch,test)
    print(json.dumps({'postgres_constraint_cases':len(cases),'passed':True,'scratch_changes_persisted':False}))
    if not args.apply_approved:return
    database='insights_audit_db'
    previous='20261018090000_RetireConnectionOutcomeMetric'
    migration=re.search(r"VALUES \('([0-9]+_EngagementMlProbability)', '8\.0\.11'\)",sql).group(1)
    if query(args.container,database,'SELECT current_database();')!=database:raise ValueError('Wrong database.')
    latest=query(args.container,database,'SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId" DESC LIMIT 1;')
    if latest==migration:
        print('ML migration already applied; no write.');return
    if latest!=previous:raise ValueError('Unexpected migration head; stop for review.')
    old_rows='SELECT coalesce(jsonb_agg(to_jsonb(r)-\'risk_probability\'-\'ml_model_version\'-\'ml_status\' ORDER BY engagement_risk_projection_id),\'[]\'::jsonb) FROM public."EngagementRiskProjection" r;'
    before=query(args.container,database,old_rows)
    sql=sql.replace('START TRANSACTION;',"START TRANSACTION; SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='60s'; SET LOCAL search_path=public;")
    query(args.container,database,sql)
    if query(args.container,database,old_rows)!=before:raise RuntimeError('Unexpected existing-row change; stop and investigate.')
    print(json.dumps({'migration':migration,'applied':True,'existing_rows_unchanged':True}))


if __name__=='__main__':
    try:main()
    except Exception:
        raise SystemExit('Engagement SQL verification stopped; no secret or table content logged.') from None
