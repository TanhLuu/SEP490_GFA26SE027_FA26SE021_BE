"""Provision only N8 service identities on the existing local broker after user notification.
No container/database is created. Credentials are kept in local runtime storage and user-secrets.
Transport switches stay off until component tests and tenant-aware storage are ready.
"""
import argparse
import json
import os
from pathlib import Path
import secrets
import subprocess
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
ROLES={'company-membership':'CompanyMembership','community-event':'CommunityEvent','notification':'Notification'}

def execute(args):
    result=subprocess.run(args,capture_output=True,text=True,encoding='utf8',timeout=30)
    if result.returncode:raise RuntimeError('Local broker configuration failed; raw diagnostics withheld.')
    return result.stdout

def settings(folder,name):
    project=ROOT/f'services/{folder}-service/src/BizConnect.{name}.API/BizConnect.{name}.API.csproj'
    identity=ET.parse(project).findtext('.//UserSecretsId')
    if not identity:raise RuntimeError('Service must declare UserSecretsId.')
    path=Path(os.environ['APPDATA'])/'Microsoft/UserSecrets'/identity/'secrets.json'
    return path,json.loads(path.read_text(encoding='utf-8-sig')) if path.exists() else {}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--authorized',action='store_true')
    args=parser.parse_args()
    if not args.authorized:parser.error('User must be notified before creating broker identities.')
    _,billing=settings('billing-payment','BillingPayment')
    if str(billing.get('RabbitMQ:VirtualHost'))!='bizconnect' or str(billing.get('RabbitMQ:Port'))!='5672':
        raise RuntimeError('Expected the existing local bizconnect broker.')
    vhosts=execute(['docker','exec','rabbitmq','rabbitmqctl','list_vhosts','name','--quiet']).splitlines()
    if 'bizconnect' not in vhosts:raise RuntimeError('Existing bizconnect vhost is required; none will be created.')
    local=Path(os.environ['LOCALAPPDATA'])/'BizConnect/DevelopmentInfrastructure/notification-broker-accounts.json'
    accounts=json.loads(local.read_text(encoding='utf-8-sig')) if local.exists() else {}
    users={line.split()[0] for line in execute(['docker','exec','rabbitmq','rabbitmqctl','list_users','--no-table-headers','--quiet']).splitlines() if line.strip()}
    for folder in ROLES:
        username=folder+'-service'
        if username in users and folder not in accounts:raise RuntimeError('Existing unmanaged service identity will not be overwritten.')
        if folder not in accounts:
            accounts[folder]={'user':username,'password':secrets.token_urlsafe(40)}
            local.parent.mkdir(parents=True,exist_ok=True);local.write_text(json.dumps(accounts,indent=2),encoding='utf8')
        account=accounts[folder]
        if username not in users:execute(['docker','exec','rabbitmq','rabbitmqctl','add_user',username,account['password']])
        queue = r'company-membership\.billing-events(\.dlq)?\.v1' if folder=='company-membership' else (r'notification\.deliveries(\.dlq)?\.v1' if folder=='notification' else r'(?!)')
        resources=r'^(bizconnect\.(events|dlx)\.v1|'+queue+r')$'
        write=r'^(bizconnect\.(events|dlx)\.v1|'+queue+r')$'
        execute(['docker','exec','rabbitmq','rabbitmqctl','set_permissions','-p','bizconnect',username,resources,write,resources])
        topic_write = r'^notification\.'+folder+r'-service\.(in_app|company_email)\.v1$' if folder=='company-membership' else (r'^notification\.community-event-service\.in_app\.v1$' if folder=='community-event' else r'(?!)')
        topic_read = r'^billing\.(invoice\.status_changed|membership_fee\.invoice_issued)\.v1$' if folder=='company-membership' else (r'^notification\.(company-membership-service\.(in_app|company_email)|community-event-service\.in_app)\.v1$' if folder=='notification' else r'(?!)')
        execute(['docker','exec','rabbitmq','rabbitmqctl','set_topic_permissions','-p','bizconnect',username,'bizconnect.events.v1',topic_write,topic_read])
        path,config=settings(folder,ROLES[folder])
        config.update({'RabbitMQ:HostName':'localhost','RabbitMQ:Port':'5672','RabbitMQ:VirtualHost':'bizconnect',
            'RabbitMQ:UserName':username,'RabbitMQ:Password':account['password'],'RabbitMQ:TlsEnabled':'false'})
        config.setdefault('NotificationBroker:Enabled','false')
        if folder=='company-membership':
            config.setdefault('RabbitMQ:Enabled','false')
            config['RabbitMQ:BillingPublisherUser']=billing['RabbitMQ:UserName']
        if folder=='notification':
            config['NotificationBroker:Publishers:company-membership-service']=accounts['company-membership']['user']
            config['NotificationBroker:Publishers:community-event-service']=accounts['community-event']['user']
        # Read again before writing so unrelated settings made by another agent are retained.
        latest=json.loads(path.read_text(encoding='utf-8-sig')) if path.exists() else {}
        latest.update({key:value for key,value in config.items() if key.startswith(('RabbitMQ:','NotificationBroker:'))})
        path.parent.mkdir(parents=True,exist_ok=True);path.write_text(json.dumps(latest,ensure_ascii=False,indent=2),encoding='utf8')
    print('Three distinct N8 identities configured in existing bizconnect vhost; existing transport switches preserved (new defaults OFF). No service restarted.')

if __name__=='__main__':
    try:main()
    except Exception:raise SystemExit('N8 local setup stopped; secrets and raw diagnostics withheld.') from None
