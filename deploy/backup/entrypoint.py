"""Install a fixed cron command. Never embed connection secrets in crontab."""
import os
import json
from pathlib import Path
import re
import shutil
from backup import read_config

RUNTIME=Path('/run/bizconnect-backup')


def prepare_runtime(config_source,pgpass_source,directory=RUNTIME):
    # Compose file-backed secrets can be world-readable inside the container.
    # libpq ignores an insecure password file, so copy into a private runtime directory.
    directory=Path(directory)
    if directory.is_symlink():raise ValueError('Unsafe runtime directory.')
    directory.mkdir(parents=True,exist_ok=True,mode=0o700);directory.chmod(0o700)
    config=read_config(config_source)
    pgpass=directory/'pgpass';runtime_config=directory/'config.json'
    if pgpass.is_symlink() or runtime_config.is_symlink():raise ValueError('Unsafe runtime file.')
    shutil.copyfile(pgpass_source,pgpass);pgpass.chmod(0o600)
    config['password_file']=str(pgpass)
    runtime_config.write_text(json.dumps(config),encoding='utf8');runtime_config.chmod(0o600)
    return runtime_config

def read_nul_env(path):
    # KEY=VALUE pairs separated by NUL bytes, as written by demo-snapshot/publish_data_image.py.
    pairs={}
    for item in Path(path).read_bytes().split(b'\0'):
        if item:
            key,_,value=item.decode().partition('=')
            pairs[key]=value
    return pairs


def libpq_escape(value):
    return value.replace('\\','\\\\').replace(':','\\:')


def generate_runtime(env_path,directory=RUNTIME):
    # Server mode: build the configuration from the demo-config volume (postgres subpath),
    # the same source every service uses. Secret values are never printed or logged.
    directory=Path(directory)
    if directory.is_symlink():raise ValueError('Unsafe runtime directory.')
    directory.mkdir(parents=True,exist_ok=True,mode=0o700);directory.chmod(0o700)
    pairs=read_nul_env(env_path)
    user=pairs.get('POSTGRES_USER');password=pairs.get('POSTGRES_PASSWORD')
    if not user or not password:raise ValueError('missing postgres credentials in demo-config')
    pgpass=directory/'pgpass';runtime_config=directory/'config.json'
    if pgpass.is_symlink() or runtime_config.is_symlink():raise ValueError('Unsafe runtime file.')
    pgpass.write_text('postgres:5432:*:'+libpq_escape(user)+':'+libpq_escape(password)+'\n',encoding='utf8')
    pgpass.chmod(0o600)
    config={'host':'postgres','port':5432,'user':user,'password_file':str(pgpass),
        'output_dir':'/backups','databases':['iam_db','platform_tenant_db','company_membership_db',
        'community_event_db','b2b_networking_db','billing_payment_db','notification_db',
        'insights_audit_db','ai_db'],'keep_days':14,'keep_minimum':3}
    runtime_config.write_text(json.dumps(config),encoding='utf8');runtime_config.chmod(0o600)
    read_config(runtime_config)
    return runtime_config


def validate_schedule(schedule):
    if not re.fullmatch(r'[0-9*/,-]+(?: [0-9*/,-]+){4}',schedule):raise ValueError('Invalid cron syntax.')
    for field,(low,high) in zip(schedule.split(),((0,59),(0,23),(1,31),(1,12),(0,7))):
        for part in field.split(','):
            pieces=part.split('/')
            if len(pieces)>2:raise ValueError('Invalid cron step.')
            base=pieces[0]
            if len(pieces)==2 and (not pieces[1].isdigit() or not 1<=int(pieces[1])<=high-low+1):raise ValueError('Invalid cron step.')
            if base=='*':continue
            bounds=base.split('-')
            if len(bounds)>2 or any(not item.isdigit() or not low<=int(item)<=high for item in bounds):raise ValueError('Cron value out of range.')
            if len(bounds)==2 and int(bounds[0])>int(bounds[1]):raise ValueError('Reversed cron range.')
            if len(pieces)==2 and len(bounds)!=2:raise ValueError('Steps require wildcard or range.')
    return schedule


def install(schedule,path):
    schedule=validate_schedule(schedule)
    path=Path(path)
    path.write_text('SHELL=/bin/sh\nPATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin\n'
        +schedule+' root /usr/bin/python3 /opt/backup/backup.py dump-all --config /run/bizconnect-backup/config.json >/proc/1/fd/1 2>/proc/1/fd/2\n')
    os.chmod(path,0o644)


if __name__=='__main__':
    os.umask(0o077)
    try:
        if Path('/run/secrets/backup_config').exists():
            # Standalone deployment (deploy/backup/compose.yml): operator-provided secrets.
            prepare_runtime('/run/secrets/backup_config','/run/secrets/backup_pgpass')
        else:
            # Server mode (deploy/compose.server.yml): self-configure from the demo-config volume.
            generate_runtime('/run/demo-config/env')
        install(os.environ.get('BACKUP_CRON_SCHEDULE','0 2 * * *'),'/etc/cron.d/bizconnect-backup')
    except (OSError,ValueError):raise SystemExit('Invalid backup runtime configuration; secret values withheld.') from None
    os.execvp('cron',['cron','-f'])
