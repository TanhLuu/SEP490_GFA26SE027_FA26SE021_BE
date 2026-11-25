"""Runtime load-test settings must not be packed into private snapshot config."""
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import subprocess

from publish_data_image import WRAPPED, content_hash, existing_content, publish_stage, write_config


class DataConfigTests(unittest.TestCase):
    def test_disabled_single_gateway_accepts_matching_slot_environments(self):
        local = {name: {} for name in WRAPPED}
        local['gateway'] = {'PUBLIC_SETTING': 'value'}
        server = {name: {} for name in WRAPPED}
        server.update({'gateway-blue': local['gateway'], 'gateway-green': local['gateway']})
        with tempfile.TemporaryDirectory() as directory:
            write_config(Path(directory), local, server)

    def test_slot_environment_difference_is_rejected(self):
        server = {'gateway-blue': {'KEY': 'one'}, 'gateway-green': {'KEY': 'two'}}
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(RuntimeError):
                write_config(Path(directory), {'gateway': {'KEY': 'one'}}, server)

    def test_load_test_slot_override_does_not_require_bundle_wrapping(self):
        local = {name: {} for name in WRAPPED}
        server = {name: {} for name in WRAPPED}
        local['k6'] = {'BASE_URL': 'http://gateway:8080'}
        server['k6'] = {'BASE_URL': 'http://gateway-blue:8080'}
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            write_config(root, local, server)
            self.assertFalse((root / 'k6').exists())
            self.assertEqual({p.name for p in root.iterdir()}, set(WRAPPED))

    def test_unexpected_service_environment_difference_is_still_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(RuntimeError):
                write_config(Path(directory), {'gateway': {'KEY': 'old'}}, {'gateway': {'KEY': 'new'}})

    def test_environment_order_does_not_change_image_content(self):
        local = {name: {} for name in WRAPPED}
        local['rabbitmq'] = {'SECOND': 'two', 'FIRST': 'one'}
        with tempfile.TemporaryDirectory() as first, tempfile.TemporaryDirectory() as second:
            write_config(Path(first), local, local)
            reordered = {**local, 'rabbitmq': {'FIRST': 'one', 'SECOND': 'two'}}
            write_config(Path(second), reordered, reordered)
            self.assertEqual(content_hash(Path(first)), content_hash(Path(second)))

    def test_rabbitmq_environment_change_changes_image_content(self):
        local = {name: {} for name in WRAPPED}
        with tempfile.TemporaryDirectory() as first, tempfile.TemporaryDirectory() as second:
            write_config(Path(first), local, local)
            updated = {**local, 'rabbitmq': {'RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS': '+sbwt none'}}
            write_config(Path(second), updated, updated)
            self.assertNotEqual(content_hash(Path(first)), content_hash(Path(second)))

    def test_snapshot_file_change_changes_fingerprint(self):
        with tempfile.TemporaryDirectory() as directory:
            stage = Path(directory)
            file = stage/'snapshot.sql'
            file.write_text('old snapshot')
            before = content_hash(stage)
            file.write_text('new snapshot')
            self.assertNotEqual(before, content_hash(stage))

    def test_rabbitmq_runtime_flags_do_not_require_repacking_bundle_config(self):
        local = {name: {} for name in WRAPPED}
        server = {**local, 'rabbitmq': {'RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS': '+sbwt none'}}
        with tempfile.TemporaryDirectory() as first, tempfile.TemporaryDirectory() as second:
            write_config(Path(first), local, local)
            write_config(Path(second), local, server)
            self.assertEqual((Path(second)/'rabbitmq/env').read_bytes(), b'')
            self.assertEqual(content_hash(Path(first)), content_hash(Path(second)))

    def test_other_rabbitmq_server_only_variables_remain_rejected(self):
        local = {name: {} for name in WRAPPED}
        server = {**local, 'rabbitmq': {'RABBITMQ_DEFAULT_VHOST': 'unexpected'}}
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(RuntimeError):
                write_config(Path(directory), local, server)

    def test_rabbitmq_runtime_flag_is_not_allowed_on_another_service(self):
        local = {name: {} for name in WRAPPED}
        server = {**local, 'iam-service': {'RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS': '+sbwt none'}}
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(RuntimeError):
                write_config(Path(directory), local, server)


class DataPublishTests(unittest.TestCase):
    def test_unchanged_content_reuses_image_without_docker_build(self):
        with tempfile.TemporaryDirectory() as directory, \
                patch('publish_data_image.existing_content', return_value=True), \
                patch('publish_data_image.subprocess.run', return_value=subprocess.CompletedProcess([], 0)) as run:
            self.assertFalse(publish_stage(Path(directory), 'ghcr.io/test/demo', ['ghcr.io/test/demo:latest'], push=True))
            self.assertEqual(run.call_count, 1)
            command = run.call_args.args[0]
            self.assertEqual(command[:5], ['docker', 'buildx', 'imagetools', 'create', '--prefer-index=false'])
            self.assertIn('--tag', command)
            self.assertTrue(command[-1].startswith('ghcr.io/test/demo:inputs-'))

    def test_new_content_builds_and_publishes_content_marker_last(self):
        with tempfile.TemporaryDirectory() as directory, \
                patch('publish_data_image.existing_content', return_value=False), \
                patch('publish_data_image.subprocess.run', return_value=subprocess.CompletedProcess([], 0)) as run:
            self.assertTrue(publish_stage(Path(directory), 'ghcr.io/test/demo', ['ghcr.io/test/demo:latest'], push=True))
            commands = [call.args[0] for call in run.call_args_list]
            self.assertEqual(commands[0][:3], ['docker', 'build', '--pull'])
            self.assertEqual(commands[1], ['docker', 'push', 'ghcr.io/test/demo:latest'])
            self.assertTrue(commands[-1][-1].startswith('ghcr.io/test/demo:inputs-'))

    def test_force_rebuild_does_not_query_registry(self):
        with tempfile.TemporaryDirectory() as directory, \
                patch('publish_data_image.existing_content') as inspect, \
                patch('publish_data_image.subprocess.run', return_value=subprocess.CompletedProcess([], 0)):
            self.assertTrue(publish_stage(Path(directory), 'ghcr.io/test/demo', [], push=True, force=True))
            inspect.assert_not_called()

    def test_registry_auth_failure_does_not_trigger_build(self):
        result = subprocess.CompletedProcess([], 1, stdout='', stderr='unauthorized')
        with patch('publish_data_image.subprocess.run', return_value=result):
            with self.assertRaises(RuntimeError):
                existing_content('ghcr.io/test/demo:inputs-hash')

    def test_missing_manifest_is_new_content(self):
        result = subprocess.CompletedProcess([], 1, stdout='', stderr='manifest unknown')
        with patch('publish_data_image.subprocess.run', return_value=result):
            self.assertFalse(existing_content('ghcr.io/test/demo:inputs-hash'))

    def test_failed_build_never_publishes_content_marker(self):
        with tempfile.TemporaryDirectory() as directory, \
                patch('publish_data_image.existing_content', return_value=False), \
                patch('publish_data_image.subprocess.run', return_value=subprocess.CompletedProcess([], 1)) as run:
            with self.assertRaises(RuntimeError):
                publish_stage(Path(directory), 'ghcr.io/test/demo', ['ghcr.io/test/demo:latest'], push=True)
            self.assertEqual(run.call_count, 1)


if __name__ == '__main__':
    unittest.main()
