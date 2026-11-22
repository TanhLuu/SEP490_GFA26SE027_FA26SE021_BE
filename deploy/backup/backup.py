"""PostgreSQL backups and guarded restore to an existing, explicitly named scratch DB.

No create/drop/truncate/clean operations. Diagnostics never echo tool stderr,
credentials, SQL data, or integrity digests. Restore defaults to plan-only.
"""
from __future__ import annotations
import argparse
from datetime import datetime, timedelta, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import uuid

KIND = 'bizconnect-pgdump-v1'
IDENTIFIER = re.compile(r'^[a-z][a-z0-9_]{0,62}$')
SCHEMA = re.compile(r'^t_(?:[0-9a-f]{32}|[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})$')
SCRATCH = re.compile(r'^bizconnect_restore_[a-z0-9][a-z0-9_]{0,39}$')


def identifier(value):
    if not isinstance(value,str) or not IDENTIFIER.fullmatch(value):
        raise ValueError('Invalid database identifier.')
    return value


def schema_name(value):
    if not isinstance(value,str) or not SCHEMA.fullmatch(value):
        raise ValueError('Expected the exact tenant schema t_<tenantId>.')
    return value


def read_config(path):
    value=json.loads(Path(path).read_text(encoding='utf-8-sig'))
    allowed={'host','port','user','password_file','output_dir','databases','keep_days','keep_minimum','tool_prefix'}
    if set(value)-allowed or not isinstance(value.get('databases'),list) or not value['databases']:
        raise ValueError('Invalid backup configuration.')
    for name in value['databases']:identifier(name)
    if not 1<=int(value.get('port',5432))<=65535 or not 1<=int(value.get('keep_days',14))<=3650:
        raise ValueError('Invalid port or retention.')
    if not 1<=int(value.get('keep_minimum',3))<=10000:
        raise ValueError('At least one verified backup must be retained.')
    if not Path(value['output_dir']).is_absolute():raise ValueError('Backup output must be an absolute path.')
    if any(x in value.get('host','') for x in ('\n','\r','\x00')):raise ValueError('Invalid host.')
    prefix=value.get('tool_prefix',[])
    if not isinstance(prefix,list) or any(not isinstance(x,str) for x in prefix):raise ValueError('Invalid tool prefix.')
    return value


class Backup:
    def __init__(self,config,*,runner=subprocess.run):
        self.config=config;self.runner=runner
        self.root=Path(config['output_dir'])
        if self.root.is_symlink():raise ValueError('Backup root may not be a symbolic link.')

    def run(self,tool,args,*,input_file=None,output_file=None):
        env=dict(os.environ)
        if self.config.get('password_file'):env['PGPASSFILE']=self.config['password_file']
        command=[*self.config.get('tool_prefix',[]),tool,*args]
        result=self.runner(command,stdin=input_file,stdout=output_file or subprocess.PIPE,
            stderr=subprocess.PIPE,env=env,check=False)
        if result.returncode:raise RuntimeError(f'{tool} failed (exit {result.returncode}); raw diagnostics withheld.')
        return result.stdout or b''

    def connection(self,database):
        return ['--no-password','--host='+self.config.get('host','postgres'),
            '--port='+str(self.config.get('port',5432)),'--username='+self.config.get('user','backup'),
            '--dbname='+identifier(database)]

    def query(self,database,sql):
        return self.run('psql',[*self.connection(database),'-X','--tuples-only','--no-align',
            '--set=ON_ERROR_STOP=1','--command='+sql]).decode().strip()

    def archive(self,path,*args,output_file=None):
        with Path(path).open('rb') as source:
            return self.run('pg_restore',list(args),input_file=source,output_file=output_file)

    @staticmethod
    def digest(path):
        value=hashlib.sha256()
        with Path(path).open('rb') as source:
            for chunk in iter(lambda:source.read(1024*1024),b''):value.update(chunk)
        return value.digest()

    def dump(self,database,schema=None):
        identifier(database)
        if database not in self.config['databases']:raise ValueError('Source database is not in the backup allowlist.')
        if schema:schema_name(schema)
        folder=self.root/(database+('__'+schema if schema else ''))
        if folder.is_symlink():raise ValueError('Backup destination may not be a symbolic link.')
        folder.mkdir(parents=True,exist_ok=True,mode=0o700)
        stamp=datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%SZ')+'-'+uuid.uuid4().hex[:8]
        path=folder/(stamp+'.dump');partial=folder/(stamp+'.partial')
        args=[*self.connection(database),'--format=custom','--no-owner','--no-privileges','--lock-wait-timeout=10s']
        if schema:args+=['--schema='+schema,'--strict-names']
        try:
            with partial.open('xb') as output:self.run('pg_dump',args,output_file=output)
            if not partial.stat().st_size:raise RuntimeError('Empty dump was rejected.')
            toc=self.archive(partial,'--list').decode()
            if '; Archive created at' not in toc and ';     dbname:' not in toc:
                raise RuntimeError('Unrecognized archive table of contents.')
            partial.replace(path)
            path.with_suffix('.integrity').write_bytes(self.digest(path))
            manifest={'kind':KIND,'database':database,'schema':schema,'archive':path.name,
                'created_at':datetime.now(timezone.utc).isoformat(),'size':path.stat().st_size,
                'status':'VERIFIED_ARCHIVE_NOT_RESTORE_TESTED'}
            path.with_suffix('.manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
            return path
        finally:
            if partial.exists():partial.unlink()

    def dump_all(self):
        self.root.mkdir(parents=True,exist_ok=True,mode=0o700)
        lock=self.root/'.backup-run.lock'
        try:stream=lock.open('x',encoding='utf8')
        except FileExistsError:raise ValueError('Another backup run holds the lock.') from None
        try:
            with stream:stream.write(str(os.getpid()))
            # No retention when any database dump in this batch fails.
            for database in self.config['databases']:self.dump(database)
            for database in self.config['databases']:self.prune(database)
        finally:lock.unlink()

    def verify(self,path):
        path=Path(path)
        if path.suffix!='.dump' or path.is_symlink():raise ValueError('Expected a trusted custom-format dump.')
        path=path.resolve(strict=True)
        manifest=json.loads(path.with_suffix('.manifest.json').read_text(encoding='utf8'))
        if manifest.get('kind')!=KIND or manifest.get('archive')!=path.name or manifest.get('size')!=path.stat().st_size:
            raise ValueError('Backup manifest does not match archive.')
        if path.with_suffix('.integrity').read_bytes()!=self.digest(path):raise ValueError('Backup integrity verification failed.')
        self.archive(path,'--list')
        return manifest

    def prune(self,database):
        # Only this program's verified whole-DB backups are subject to retention.
        # Partial/schema/manual archives are never removed by this routine.
        folder=self.root/identifier(database)
        if not folder.exists():return 0
        if folder.is_symlink() or folder.resolve().parent!=self.root.resolve():raise ValueError('Unsafe retention directory.')
        entries=[]
        for item in folder.glob('*.dump'):
            if item.is_symlink():continue
            try:
                m=self.verify(item)
                if m['database']!=database or m['schema'] is not None:continue
                entries.append((datetime.fromisoformat(m['created_at']),item))
            except (OSError,ValueError,KeyError,RuntimeError):continue
        entries.sort(reverse=True)
        cutoff=datetime.now(timezone.utc)-timedelta(days=int(self.config.get('keep_days',14)))
        removed=0
        for created,path in entries[int(self.config.get('keep_minimum',3)):]:
            if created>=cutoff:continue
            # Resolved targets must remain under this exact DB backup directory.
            files=[path,path.with_suffix('.integrity'),path.with_suffix('.manifest.json')]
            if any(p.is_symlink() or p.resolve().parent!=folder.resolve() for p in files):continue
            for p in files:p.unlink()
            removed+=1
        return removed

    def restore(self,path,target,confirmation,*,schema=None,apply=False,plan_file=None):
        manifest=self.verify(path)
        if (not SCRATCH.fullmatch(target) or target!=confirmation or target==manifest['database']
                or target in self.config['databases']):
            raise ValueError('Restore requires the explicitly confirmed scratch database bizconnect_restore_<name>.')
        if schema:schema_name(schema)
        if manifest['schema'] and schema!=manifest['schema']:
            raise ValueError('Schema restore must select the exact schema in its manifest.')
        if schema and not manifest['schema']:
            raise ValueError('Create a dedicated schema archive before restoring a tenant.')
        if self.query(target,'SELECT current_database()')!=target:raise ValueError('Target database identity mismatch.')
        existing=self.query(target,"SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname NOT IN ('pg_catalog','information_schema') AND n.nspname NOT LIKE 'pg_toast%' AND c.relkind IN ('r','p','v','m','S','f')")
        if existing!='0':raise ValueError('Scratch database must contain no user tables/views/sequences.')
        args=['--no-owner','--no-privileges','--no-tablespaces','--exit-on-error']
        # pg_restore --schema omits the SCHEMA TOC entry itself. A verified schema
        # archive already contains exactly the requested schema; restore it whole
        # so its CREATE SCHEMA runs inside the same guarded transaction.
        if not apply:
            if plan_file is None:raise ValueError('Select a private SQL preview file before restoring.')
            preview=Path(plan_file)
            with preview.open('xb') as output:self.archive(path,*args,'--file=-',output_file=output)
            return 'PLAN_ONLY'
        self.archive(path,*args,'--single-transaction',*self.connection(target))
        return 'RESTORED_SCRATCH_ONLY'


def main():
    os.umask(0o077)
    parser=argparse.ArgumentParser(description='Backup PostgreSQL; restore chỉ vào DB tạm được chỉ định.')
    parser.add_argument('action',choices=('dump-all','dump-schema','restore'))
    parser.add_argument('--config',required=True)
    parser.add_argument('--database');parser.add_argument('--schema')
    parser.add_argument('--archive');parser.add_argument('--target-database')
    parser.add_argument('--confirm-target');parser.add_argument('--plan-file')
    parser.add_argument('--apply',action='store_true')
    args=parser.parse_args()
    try:
        backup=Backup(read_config(args.config))
        if args.action=='dump-all':
            backup.dump_all()
            print('Đã backup và kiểm tra archive cho toàn bộ DB được cấu hình; chưa thử restore.')
        elif args.action=='dump-schema':
            if not args.database or not args.schema:raise ValueError('Database and exact tenant schema are required.')
            backup.dump(args.database,schema_name(args.schema))
            print('Đã backup riêng schema hiệp hội và kiểm tra archive; chưa thử restore.')
        else:
            if not args.archive or not args.target_database or not args.confirm_target:raise ValueError('Missing restore arguments.')
            state=backup.restore(args.archive,args.target_database,args.confirm_target,schema=args.schema,
                apply=args.apply,plan_file=args.plan_file)
            print('Đã xuất SQL xem trước; chưa ghi DB.' if state=='PLAN_ONLY' else 'Đã restore vào đúng DB tạm được chỉ định.')
    except (ValueError,OSError,RuntimeError,KeyError,TypeError):
        parser.exit(1,'Không hoàn tất backup/restore. Không tạo/xóa DB; kiểm tra cấu hình, quyền và archive.\n')


if __name__=='__main__':main()
