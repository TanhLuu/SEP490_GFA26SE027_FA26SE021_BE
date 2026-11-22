"""Package the current working source and private snapshot for a new machine.

Includes tracked/ordinary untracked source (without Git metadata or ignored
secrets/builds) plus the explicitly authorized private bundle. No commit/push.
"""
import hashlib
import json
from pathlib import Path
import stat
import subprocess
import zipfile

ROOT=Path(__file__).resolve().parents[2]
HERE=Path(__file__).resolve().parent


def main():
    bundle=HERE/'bundle'; manifest=json.loads((bundle/'manifest.json').read_text())
    for line in (bundle/'checksums.sha256').read_text().splitlines():
        expected,name=line.split('  ',1); file=bundle/name
        if not file.resolve().is_relative_to(bundle.resolve()): raise RuntimeError('Unsafe bundle path')
        with file.open('rb') as f:
            if hashlib.file_digest(f,'sha256').hexdigest()!=expected: raise RuntimeError('Bundle checksum mismatch')
    raw=subprocess.check_output(['git','-C',str(ROOT),'ls-files','--cached','--others','--exclude-standard','-z'])
    source=sorted(set(raw.decode('utf-8').strip('\0').split('\0')))
    target=HERE/'bizconnect-demo-ready.zip'
    files=[]
    for name in source:
        file=ROOT/name
        if not file.is_file(): continue
        # Refuse external-link traversal in an otherwise distributable source tree.
        if not file.resolve().is_relative_to(ROOT) or file.is_symlink() or getattr(file.stat(),'st_file_attributes',0)&stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise RuntimeError('Source contains an unsafe link')
        files.append((file,name))
    files += [(p,p.relative_to(ROOT).as_posix()) for p in sorted(bundle.rglob('*')) if p.is_file()]
    names={name for _,name in files}
    for required in ['compose.yml','compose.build.yml','.dockerignore','deploy/demo-snapshot/restore.sh','deploy/demo-snapshot/compose.yml',
                     'deploy/demo-snapshot/bundle/manifest.json',
                     *['deploy/demo-snapshot/bundle/databases/'+name+'_db.sql' for name in
                       ['iam','platform_tenant','company_membership','community_event','b2b_networking','billing_payment','notification','insights_audit','ai']]]:
        if required not in names: raise RuntimeError('Missing deployment file')
    with zipfile.ZipFile(target,'w',zipfile.ZIP_DEFLATED) as archive:
        for file,name in files: archive.write(file,name)
    with zipfile.ZipFile(target) as archive:
        if archive.testzip() is not None: raise RuntimeError('Transfer package CRC failure')
    with target.open('rb') as file: checksum=hashlib.file_digest(file,'sha256').hexdigest()
    (HERE/'bizconnect-demo-ready.sha256').write_text(checksum+'  '+target.name+'\n',newline='\n')
    (HERE/'results/package.json').write_text(json.dumps({'archive':str(target),'sha256':checksum,'bytes':target.stat().st_size,
        'source_files':len(source),'snapshot_id':manifest['snapshot_id']},indent=2)+'\n')
    print('Current source + snapshot packaged and CRC verified: '+str(target))
    print('Size: '+str(target.stat().st_size)+' bytes')


if __name__=='__main__':
    try: main()
    except Exception as error:
        print('Packaging failed: '+(str(error) if isinstance(error,RuntimeError) else type(error).__name__))
        raise SystemExit(1)
