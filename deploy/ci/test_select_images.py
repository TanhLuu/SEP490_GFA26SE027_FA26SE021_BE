"""Image selection checks using repository Dockerfiles; no builds or registry access."""
import subprocess
import unittest
from unittest.mock import patch
import json
import os
from pathlib import Path
import sys
import tempfile

from select_images import ROOT, SERVICES, changed_paths, select


def names(paths, **options):
    return {row['service'] for row in select(paths, **options)['include']}


class SelectionTests(unittest.TestCase):
    def test_current_gateway_changes_select_only_gateway(self):
        self.assertEqual(names([
            'gateway/src/BizConnect.Gateway/Program.cs',
            'gateway/src/BizConnect.Gateway/appsettings.json',
            'gateway/src/BizConnect.Gateway/Caching/PublicReadCachePolicy.cs',
            'deploy/compose.server.yml', 'deploy/docker-compose.yml',
            'deploy/ci/select_images.py', 'tests/loadtests/run-all.sh',
        ]), {'gateway'})

    def test_every_service_directory_selects_that_service(self):
        for service in SERVICES:
            folder = 'gateway' if service == 'gateway' else f'services/{service}-service'
            with self.subTest(service=service):
                self.assertEqual(names([f'{folder}/some/nested/File.txt']), {service})

    def test_shared_dotnet_inputs_do_not_rebuild_ai(self):
        for path in ('building-blocks/Caching/Cache.cs', 'Directory.Build.props', 'Directory.Build.targets', '.dockerignore'):
            with self.subTest(path=path):
                self.assertEqual(names([path]), set(SERVICES)-{'ai'})

    def test_grpc_changes_rebuild_consumers_without_gateway_or_ai(self):
        self.assertEqual(names(['contracts/grpc/iam/v1/account_service.proto']), set(SERVICES)-{'gateway', 'ai'})

    def test_ai_only_copies_its_runtime_inputs(self):
        for path in ('services/ai-service/app/main.py', 'services/ai-service/pyproject.toml',
                     'services/ai-service/Dockerfile', 'services/ai-service/.dockerignore'):
            with self.subTest(path=path):
                self.assertEqual(names([path]), {'ai'})
        # Tests are not copied into the image but are run by CI, so a test change rebuilds too.
        self.assertEqual(names(['services/ai-service/tests/test_api.py']), {'ai'})

    def test_move_between_services_selects_both_sides(self):
        self.assertEqual(names(['services/iam-service/src/deleted.cs',
                                'services/notification-service/src/added.cs']), {'iam', 'notification'})

    def test_shared_and_direct_changes_are_built_once(self):
        self.assertEqual(names(['building-blocks/Caching/Cache.cs',
                                'gateway/src/BizConnect.Gateway/Program.cs']), set(SERVICES)-{'ai'})

    def test_ci_definition_change_rebuilds_every_service(self):
        for path in ('.github/workflows/service-ci.yml', '.github/workflows/build-images.yml'):
            with self.subTest(path=path):
                self.assertEqual(names([path]), set(SERVICES))

    def test_empty_or_deployment_only_changes_select_no_services(self):
        self.assertEqual(names([]), set())
        self.assertEqual(names(['deploy/compose.server.yml', 'docs/readme.md']), set())

    def test_documentation_changes_select_no_services(self):
        self.assertEqual(names(['services/iam-service/tests/README.md', 'contracts/api/account-lock.md',
                                'services/ai-service/docs/assistant-understanding.md']), set())
        self.assertEqual(names(['services/iam-service/README.md', 'services/ai-service/app/main.py']), {'ai'})

    def test_explicit_baseline_and_renames_are_compared_safely(self):
        result = subprocess.CompletedProcess([], 0, b'gateway/old.cs\0services/iam-service/src/new.cs\0')
        with patch('select_images.subprocess.run', return_value=result) as run:
            self.assertEqual(changed_paths('old-commit', 'new-commit'),
                             ['gateway/old.cs', 'services/iam-service/src/new.cs'])
            self.assertEqual(run.call_args.args[0],
                             ['git', 'diff', '--no-renames', '--name-only', '-z', 'old-commit', 'new-commit', '--'])

    def test_missing_baseline_fails_instead_of_skipping_images(self):
        with patch('select_images.subprocess.run', return_value=subprocess.CompletedProcess([], 128, b'')):
            with self.assertRaises(RuntimeError):
                changed_paths('missing-commit', 'HEAD')

    def test_new_branch_compares_all_files_instead_of_only_last_commit(self):
        with patch('select_images.subprocess.run', return_value=subprocess.CompletedProcess([], 0, b'gateway/src/a.cs\0')) as run:
            self.assertEqual(changed_paths('0'*40, 'HEAD'), ['gateway/src/a.cs'])
            self.assertEqual(run.call_args.args[0], ['git', 'ls-tree', '-r', '--name-only', '-z', 'HEAD'])

    def test_manual_service_list_writes_valid_action_outputs(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory)/'outputs'
            result = subprocess.run([sys.executable, '-B', str(ROOT/'deploy/ci/select_images.py'),
                                     '--services', 'gateway,notification,gateway'], capture_output=True, text=True,
                                    env={**os.environ, 'GITHUB_OUTPUT': str(output)})
            self.assertEqual(result.returncode, 0, result.stderr)
            matrix = json.loads(result.stdout)
            self.assertEqual([row['service'] for row in matrix['include']], ['gateway', 'notification'])
            self.assertIn('has_images=true', output.read_text())
            self.assertEqual(json.loads(output.read_text().splitlines()[0].removeprefix('matrix=')), matrix)

    def test_manual_all_remains_explicit_full_release(self):
        result = subprocess.run([sys.executable, '-B', str(ROOT/'deploy/ci/select_images.py'), '--services', 'all'],
                                capture_output=True, text=True, env={k:v for k,v in os.environ.items() if k != 'GITHUB_OUTPUT'})
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual({row['service'] for row in json.loads(result.stdout)['include']}, set(SERVICES))

    def test_manual_list_accepts_spaces(self):
        result = subprocess.run([sys.executable, '-B', str(ROOT/'deploy/ci/select_images.py'), '--services', 'iam, gateway ,ai'],
                                capture_output=True, text=True, env={k:v for k,v in os.environ.items() if k != 'GITHUB_OUTPUT'})
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual([row['service'] for row in json.loads(result.stdout)['include']], ['iam', 'gateway', 'ai'])

    def test_invalid_service_fails_without_emitting_a_matrix(self):
        for value in ('unknown', 'iam,unknown', ','):
            with self.subTest(value=value):
                result = subprocess.run([sys.executable, '-B', str(ROOT/'deploy/ci/select_images.py'), '--services', value],
                                        capture_output=True, text=True)
                self.assertNotEqual(result.returncode, 0)
                self.assertEqual(result.stdout, '')


if __name__ == '__main__':
    unittest.main()
