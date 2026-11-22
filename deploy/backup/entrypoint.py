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
        prepare_runtime('/run/secrets/backup_config','/run/secrets/backup_pgpass')
        install(os.environ.get('BACKUP_CRON_SCHEDULE','0 2 * * *'),'/etc/cron.d/bizconnect-backup')
    except (OSError,ValueError):raise SystemExit('Invalid backup runtime configuration; secret values withheld.') from None
    os.execvp('cron',['cron','-f'])
