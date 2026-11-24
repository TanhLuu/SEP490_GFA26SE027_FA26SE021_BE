"""Server backup credentials, allowlist and runtime-file protections."""
import json
import os
from pathlib import Path
import tempfile
import unittest

from entrypoint import generate_runtime, install


class RuntimeTests(unittest.TestCase):
    @unittest.skipIf(os.name == 'nt', 'Server runtime uses Linux absolute paths')
    def test_server_runtime_uses_fixed_allowlist_and_escaped_pgpass(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            env = root / 'env'
            env.write_bytes(b'POSTGRES_USER=operator\0POSTGRES_PASSWORD=a:b\\c=secret\0')
            path = generate_runtime(env, root / 'runtime')
            config = json.loads(path.read_text())
            self.assertEqual(len(config['databases']), 9)
            self.assertIn('billing_payment_db', config['databases'])
            self.assertEqual((config['keep_days'], config['keep_minimum']), (14, 3))
            self.assertEqual(Path(config['password_file']).read_text(), 'postgres:5432:*:operator:a\\:b\\\\c=secret\n')
            self.assertNotIn('secret', path.read_text())
            if os.name != 'nt':
                self.assertEqual(path.stat().st_mode & 0o777, 0o600)
                self.assertEqual(path.parent.stat().st_mode & 0o777, 0o700)
                self.assertEqual(Path(config['password_file']).stat().st_mode & 0o777, 0o600)

    def test_missing_credentials_fail_without_runtime_files(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            env = root / 'env'
            env.write_bytes(b'POSTGRES_USER=postgres\0')
            with self.assertRaises(ValueError):
                generate_runtime(env, root / 'runtime')
            self.assertFalse((root / 'runtime/pgpass').exists())

    @unittest.skipIf(os.name == 'nt', 'Linux runtime symlink protection')
    def test_symlink_runtime_file_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            env = root / 'env'
            env.write_bytes(b'POSTGRES_USER=postgres\0POSTGRES_PASSWORD=fixture\0')
            runtime = root / 'runtime'
            runtime.mkdir()
            outside = root / 'outside'
            outside.write_text('preserve')
            (runtime / 'pgpass').symlink_to(outside)
            with self.assertRaises(ValueError):
                generate_runtime(env, runtime)
            self.assertEqual(outside.read_text(), 'preserve')

    def test_schedule_contains_only_fixed_command(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / 'cron'
            install('0 19 * * *', path)
            self.assertIn('0 19 * * * root /usr/bin/python3', path.read_text())
            for bad in ('0 25 * * *', '* * * * *; echo secret', '0 19 * * *\nmalicious'):
                with self.assertRaises(ValueError):
                    install(bad, path)


if __name__ == '__main__':
    unittest.main()
