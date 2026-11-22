"""Prepare the nine SQL seeds from an existing private, verified snapshot."""
import argparse
import importlib.util
import json
from pathlib import Path
import zipfile

HERE=Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location('snapshot_export',HERE/'export.py')
ex=importlib.util.module_from_spec(spec); spec.loader.exec_module(ex)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source-container',required=True); args=parser.parse_args()
    bundle=HERE/'bundle'; manifest=json.loads((bundle/'manifest.json').read_text())
    # Verify the original bundle before generating anything from it.
    for line in (bundle/'checksums.sha256').read_text().splitlines():
        expected,name=line.split('  ',1); file=bundle/name
        if not file.resolve().is_relative_to(bundle.resolve()) or ex.digest(file)!=expected:
            raise RuntimeError('Bundle checksum/path verification failed')
    for db in manifest['databases']:
        seed=ex.prepare_seed_sql(args.source_container,bundle/'databases'/(db+'.dump'))
        manifest['databases'][db]['seed_sql']={'file':seed.relative_to(bundle).as_posix(),'sha256':ex.digest(seed)}
        print(db+': SQL seed prepared',flush=True)
    manifest['seed_format']='SQL'
    ex.write(bundle/'manifest.json',json.dumps(manifest,indent=2)+'\n')
    ex.write(bundle/'checksums.sha256',''.join(ex.digest(p)+'  '+p.relative_to(bundle).as_posix()+'\n'
      for p in sorted(bundle.rglob('*')) if p.is_file() and p.name!='checksums.sha256'))
    with zipfile.ZipFile(HERE/'bundle.zip','w',zipfile.ZIP_DEFLATED) as archive:
        for file in sorted(bundle.rglob('*')):
            if file.is_file(): archive.write(file,'bundle/'+file.relative_to(bundle).as_posix())
    with zipfile.ZipFile(HERE/'bundle.zip') as archive:
        if archive.testzip() is not None: raise RuntimeError('Private seed archive CRC verification failed')
    print('Nine SQL seeds packaged; source database was not modified.',flush=True)


if __name__=='__main__':
    try: main()
    except Exception as error:
        print('SQL seed preparation failed: '+(str(error) if isinstance(error,RuntimeError) else type(error).__name__))
        raise SystemExit(1)
