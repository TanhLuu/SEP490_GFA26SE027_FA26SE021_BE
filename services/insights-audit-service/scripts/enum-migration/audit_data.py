"""Read-only audit of the two application databases; never backs up or modifies data."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import json,subprocess,sys
ROOT=Path(__file__).resolve().parents[4]
TARGETS={
 'insights-audit-service':('insights_audit_db',{
  'EngagementNarrativeJob':{'status':'QUEUED RUNNING SUCCEEDED FAILED','rationale_source':'AI RULES'},
  'AuditExportJob':{'status':'QUEUED PROCESSING READY FAILED EXPIRED'},
  'ReportExportJob':{'status':'QUEUED PROCESSING READY FAILED EXPIRED'},
  'AuditEvent':{'category':'SECURITY BUSINESS ADMIN PAYMENT PRIVILEGED_ACCESS','actor_type':'ACCOUNT SYSTEM PROVIDER'},
  'MetricSnapshot':{'dimension_type':'NONE PACKAGE INDUSTRY EVENT_TYPE OTHER'},
  'InboxMessage':{'status':'PENDING PROCESSED FAILED'}}),
 'community-event-service':('community_event_db',{
  'articles':{'status':'DRAFT PUBLISHED ARCHIVED','visibility':'PUBLIC MEMBERS_ONLY'},
  'article_media':{'media_type':'IMAGE FILE VIDEO_LINK'},
  'events':{'status':'DRAFT PUBLISHED OPEN CLOSED CANCELLED COMPLETED','visibility':'MEMBERS_ONLY PUBLIC'},
  'event_registrations':{'status':'PENDING_PAYMENT CONFIRMED CANCELLED WAITLISTED'},
  'surveys':{'status':'DRAFT OPEN CLOSED CANCELLED'},
  'survey_audiences':{'audience_type':'ALL_MEMBERS MEMBERSHIP_PACKAGE'},
  'survey_questions':{'question_type':'SINGLE_CHOICE MULTIPLE_CHOICE TEXT RATING NUMBER'},
  'voting_sessions':{'status':'DRAFT OPEN CLOSED CANCELLED','result_visibility':'INTERNAL_ONLY PUBLISHED_AFTER_CLOSE'},
  'attendances':{'method':'QR MANUAL OFFLINE_SYNC'},
  'inbox_messages':{'status':'PENDING PROCESSED FAILED'},'outbox_messages':{'status':'PENDING PUBLISHED FAILED'}})}
def qi(s):return '"'+s.replace('"','""')+'"'
def query(db,sql):
 r=subprocess.run(['docker','exec','-i','-e','PGOPTIONS=-c default_transaction_read_only=on -c statement_timeout=30000','postgres-pgvector','psql','-XqAt','-U','postgres','-d',db,'-v','ON_ERROR_STOP=1'],input=sql.encode(),capture_output=True)
 if r.returncode:raise RuntimeError(db+': '+r.stderr.decode()[:200])
 return json.loads(r.stdout)
def audit(entry):
 service,(db,tables)=entry;report=[];bad=[]
 for table,columns in tables.items():
  schemas=query(db,"SELECT coalesce(json_agg(table_schema),'[]') FROM information_schema.tables WHERE table_name='"+table+"' AND (table_schema='public' OR table_schema ~ '^t_[0-9a-f]{32}$')")
  if not schemas:bad.append({'missing_table':table});continue
  for schema in schemas:
   for column,allowed in columns.items():
    rows=query(db,'SELECT coalesce(json_agg(x),\'[]\') FROM (SELECT '+qi(column)+' value,count(*) rows FROM '+qi(schema)+'.'+qi(table)+' GROUP BY '+qi(column)+')x')
    invalid=[row for row in rows if row['value'] not in allowed.split() and not(column=='rationale_source' and row['value'] is None)]
    report.append({'schema':schema,'table':table,'column':column,'allowed':allowed.split(),'values':rows,'valid':not invalid})
    if invalid:bad.append(report[-1])
 out=ROOT/'services'/service/'.artifacts/enum-status-20261027';out.mkdir(parents=True,exist_ok=True)
 (out/'application-data-audit.json').write_text(json.dumps(report,indent=2),encoding='utf8')
 return {'service':service,'checked_schema_columns':len(report),'mismatches':bad}
results=list(ThreadPoolExecutor(max_workers=2).map(audit,TARGETS.items()))
for result in results:print(json.dumps(result))
sys.exit(1 if any(result['mismatches'] for result in results) else 0)
