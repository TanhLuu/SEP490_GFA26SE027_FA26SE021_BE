"""Runtime load-test settings must not be packed into private snapshot config."""
from pathlib import Path
import tempfile
import unittest

from publish_data_image import WRAPPED, write_config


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


if __name__ == '__main__':
    unittest.main()
