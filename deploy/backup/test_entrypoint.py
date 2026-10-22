from pathlib import Path
import json
import os
import stat
import tempfile
import unittest
from entrypoint import install,validate_schedule,prepare_runtime


class CronTests(unittest.TestCase):
    def test_rejects_injection_and_out_of_range_schedule(self):
        for value in ('0 99 * * *','60 2 * * *','0 2 0 * *','0 2 * 13 *','0 2 * * 8','*/0 2 * * *',
            '0 2 * * *\n* * * * * root malicious','0 2 * * 4-1','0 2 * * *;id','0 2 * *'):
            with self.subTest(schedule=value):
                with self.assertRaises(ValueError):validate_schedule(value)

    def test_fixed_command_without_secret_in_crontab(self):
        with tempfile.TemporaryDirectory() as d:
            path=Path(d)/'cron';install('0 2 * * *',path)
            content=path.read_text()
            self.assertEqual(len(content.splitlines()),3)
            self.assertIn('--config /run/bizconnect-backup/config.json',content)
            self.assertNotIn('PGPASSWORD',content);self.assertNotIn('password=',content)

    def test_lists_ranges_and_steps(self):
        self.assertEqual(validate_schedule('*/15 1-3 * 1,6 1-5'),'*/15 1-3 * 1,6 1-5')

    def test_secret_mount_is_copied_to_private_libpq_runtime_file(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d);config=root/'config.json';source=root/'source.pgpass'
            config.write_text(json.dumps(dict(output_dir=str(root.resolve()),databases=['test_db'],password_file='/run/secrets/backup_pgpass')))
            source.write_text('test-only-not-a-real-credential')
            output=prepare_runtime(config,source,root/'private')
            copied=Path(json.loads(output.read_text())['password_file'])
            self.assertEqual(copied.read_text(),source.read_text())
            self.assertNotEqual(copied,source)
            if os.name!='nt':
                self.assertEqual(stat.S_IMODE(copied.stat().st_mode),0o600)
                self.assertEqual(stat.S_IMODE(copied.parent.stat().st_mode),0o700)


if __name__=='__main__':unittest.main()
