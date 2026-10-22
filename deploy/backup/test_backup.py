import importlib.util
import json
from pathlib import Path
import tempfile
from types import SimpleNamespace
import unittest
from datetime import datetime,timedelta,timezone

spec=importlib.util.spec_from_file_location('backup',Path(__file__).with_name('backup.py'))
b=importlib.util.module_from_spec(spec);spec.loader.exec_module(b)


class BackupTests(unittest.TestCase):
    def setup_backup(self,folder):
        calls=[]
        def runner(command,**kwargs):
            calls.append(command)
            if 'pg_dump' in command:
                kwargs['stdout'].write(b'PGDMP-native-fixture');output=b''
            elif 'psql' in command:
                query=next(x for x in command if x.startswith('--command='))
                output=b'bizconnect_restore_example\n' if 'current_database' in query else b'0\n'
            elif '--list' in command:output=b'; Archive created at fixture\n;     dbname: source_db\n'
            elif kwargs.get('stdout') is not None and hasattr(kwargs['stdout'],'write'):
                kwargs['stdout'].write(b'-- private SQL preview\n');output=b''
            else:output=b''
            return SimpleNamespace(returncode=0,stdout=output,stderr=b'')
        return b.Backup(dict(output_dir=folder,databases=['source_db'],host='localhost',user='reader',
            keep_days=1,keep_minimum=1),runner=runner),calls

    def test_schema_and_database_identifiers_are_exact(self):
        for value in ('public','t_*','t_123','t_00000000-0000-0000-0000-000000000000;select'):
            with self.assertRaises(ValueError):b.schema_name(value)
        self.assertEqual(b.schema_name('t_'+'a'*32),'t_'+'a'*32)
        for value in ('source;delete','postgres://host/db','DB-NAME'):
            with self.assertRaises(ValueError):b.identifier(value)

    def test_dump_is_verified_and_schema_selection_is_strict(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d);path=backup.dump('source_db','t_'+'a'*32)
            self.assertEqual(backup.verify(path)['schema'],'t_'+'a'*32)
            self.assertIn('--strict-names',calls[0]);self.assertIn('--format=custom',calls[0])
            self.assertTrue(path.with_suffix('.integrity').is_file())

    def test_altered_archive_is_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            backup,_=self.setup_backup(d);path=backup.dump('source_db');path.write_bytes(b'corrupt')
            with self.assertRaises(ValueError):backup.verify(path)

    def test_restore_rejects_application_source_and_unconfirmed_targets(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d);path=backup.dump('source_db')
            for target,confirmation in [('source_db','source_db'),('iam_db','iam_db'),
                ('bizconnect_restore_example','another'),('postgres','postgres')]:
                with self.assertRaises(ValueError):backup.restore(path,target,confirmation,apply=True)
            self.assertFalse(any('psql' in call for call in calls))

    def test_plan_only_does_not_restore_or_create_database(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d);path=backup.dump('source_db');sql=Path(d)/'private.sql'
            self.assertEqual(backup.restore(path,'bizconnect_restore_example','bizconnect_restore_example',plan_file=sql),'PLAN_ONLY')
            self.assertTrue(sql.is_file())
            self.assertFalse(any('--single-transaction' in call for call in calls))

    def test_restore_only_adds_to_empty_confirmed_scratch(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d);path=backup.dump('source_db')
            self.assertEqual(backup.restore(path,'bizconnect_restore_example','bizconnect_restore_example',apply=True),'RESTORED_SCRATCH_ONLY')
            command=calls[-1]
            self.assertIn('--single-transaction',command)
            self.assertIn('--dbname=bizconnect_restore_example',command)
            self.assertFalse(any(x in command for x in ('--clean','--create','--disable-triggers')))

    def test_nonempty_scratch_and_wrong_schema_are_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            backup,_=self.setup_backup(d);schema='t_'+'b'*32;path=backup.dump('source_db',schema)
            with self.assertRaises(ValueError):backup.restore(path,'bizconnect_restore_example','bizconnect_restore_example',schema='t_'+'a'*32,apply=True)
            backup.query=lambda _,sql:'bizconnect_restore_example' if 'current_database' in sql else '1'
            with self.assertRaises(ValueError):backup.restore(path,'bizconnect_restore_example','bizconnect_restore_example',schema=schema,apply=True)

    def test_dedicated_schema_archive_keeps_its_schema_creation_entry(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d);schema='t_'+'b'*32;path=backup.dump('source_db',schema)
            backup.restore(path,'bizconnect_restore_example','bizconnect_restore_example',schema=schema,apply=True)
            command=calls[-1]
            self.assertIn('--single-transaction',command)
            self.assertFalse(any(value.startswith('--schema') for value in command))

    def test_full_database_archive_cannot_be_used_as_a_partial_schema_restore(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d);path=backup.dump('source_db')
            with self.assertRaises(ValueError):backup.restore(path,'bizconnect_restore_example','bizconnect_restore_example',schema='t_'+'b'*32,apply=True)
            self.assertFalse(any('psql' in call for call in calls))

    def test_retention_keeps_minimum_and_ignores_foreign_files(self):
        with tempfile.TemporaryDirectory() as d:
            backup,_=self.setup_backup(d)
            for _ in range(3):
                path=backup.dump('source_db');m=path.with_suffix('.manifest.json')
                value=json.loads(m.read_text());value['created_at']=(datetime.now(timezone.utc)-timedelta(days=30)).isoformat();m.write_text(json.dumps(value))
            foreign=Path(d)/'source_db'/'manual.dump';foreign.write_bytes(b'not-owned')
            self.assertEqual(backup.prune('source_db'),2)
            self.assertEqual(len(list((Path(d)/'source_db').glob('*.manifest.json'))),1)
            self.assertTrue(foreign.exists())

    def test_failed_tool_never_includes_raw_diagnostics(self):
        with tempfile.TemporaryDirectory() as d:
            backup,_=self.setup_backup(d)
            backup.runner=lambda *a,**k:SimpleNamespace(returncode=2,stdout=b'',stderr=b'private-credential-value')
            with self.assertRaises(RuntimeError) as caught:backup.dump('source_db')
            self.assertNotIn('private-credential-value',str(caught.exception))
            self.assertFalse(list(Path(d).rglob('*.partial')))

    def test_overlapping_cron_run_is_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            backup,calls=self.setup_backup(d)
            (Path(d)/'.backup-run.lock').write_text('other-process')
            with self.assertRaises(ValueError):backup.dump_all()
            self.assertEqual(calls,[])

    def test_failed_batch_never_prunes_existing_backups(self):
        with tempfile.TemporaryDirectory() as d:
            backup,_=self.setup_backup(d);pruned=[]
            backup.dump=lambda _:(_ for _ in ()).throw(RuntimeError('dump failed'))
            backup.prune=lambda db:pruned.append(db)
            with self.assertRaises(RuntimeError):backup.dump_all()
            self.assertEqual(pruned,[])
            self.assertFalse((Path(d)/'.backup-run.lock').exists())


if __name__=='__main__':unittest.main()
