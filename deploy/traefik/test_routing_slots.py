"""Tests for the server-mode blue/green helpers in routing.py (active.yml handling).

No network, no containers: probes are injected, files live in a temp directory.
"""
import json
from pathlib import Path
import shutil
import tempfile
import unittest

from routing import COMPONENTS, active_slot, set_active

SEED = Path(__file__).resolve().parent / 'server' / 'dynamic' / 'active.yml'


class SlotTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(tempfile.mkdtemp(prefix='routing-slots-'))
        self.addCleanup(shutil.rmtree, self.root, ignore_errors=True)
        self.path = self.root / 'active.yml'
        shutil.copyfile(SEED, self.path)

    def probe(self, result=True):
        calls = []
        def fake(url, *, host=None, slot=None, timeout=3, path='/health/ready', header=None):
            calls.append(dict(url=url, host=host, slot=slot, path=path, header=header))
            return result if not callable(result) else result(calls)
        fake.calls = calls
        return fake

    def test_seed_defaults_to_blue(self):
        self.assertEqual(active_slot(self.path, 'gateway'), 'blue')
        self.assertEqual(active_slot(self.path, 'web'), 'blue')

    def test_unknown_component_rejected(self):
        with self.assertRaises(KeyError):
            active_slot(self.path, 'apk')

    def test_corrupt_active_service_rejected(self):
        data = json.loads(self.path.read_text(encoding='utf8'))
        data['http']['services']['gateway']['weighted']['services'][0]['name'] = 'elsewhere'
        self.path.write_text(json.dumps(data), encoding='utf8')
        with self.assertRaises(ValueError):
            active_slot(self.path, 'gateway')

    def test_switch_gateway_updates_service_and_header(self):
        result = set_active(self.path, 'gateway', 'green', 'http://gateway-green:8080',
                            'http://traefik:8080', 'example.test', probe=self.probe(), delay=lambda s: None)
        self.assertEqual(result, 'green')
        data = json.loads(self.path.read_text(encoding='utf8'))
        self.assertEqual(data['http']['services']['gateway']['weighted']['services'],
                         [{'name': 'gateway-green-slot', 'weight': 1}])
        self.assertEqual(data['http']['middlewares']['gateway-active-slot']['headers']
                         ['customResponseHeaders']['X-BizConnect-Gateway-Slot'], 'green')
        # The web component must be untouched.
        self.assertEqual(active_slot(self.path, 'web'), 'blue')

    def test_switch_web_uses_root_probe_path_and_web_header(self):
        probe = self.probe()
        set_active(self.path, 'web', 'green', 'http://web-green:80',
                   'http://traefik:8080', 'example.test', probe=probe, delay=lambda s: None)
        self.assertTrue(all(c['path'] == '/' for c in probe.calls))
        self.assertTrue(all(c['header'] == 'X-BizConnect-Web-Slot' for c in probe.calls))
        self.assertEqual(active_slot(self.path, 'web'), 'green')
        self.assertEqual(active_slot(self.path, 'gateway'), 'blue')

    def test_candidate_failure_keeps_file(self):
        before = self.path.read_text(encoding='utf8')
        with self.assertRaises(ValueError):
            set_active(self.path, 'gateway', 'green', 'http://gateway-green:8080',
                       'http://traefik:8080', 'example.test', probe=self.probe(False), delay=lambda s: None)
        self.assertEqual(self.path.read_text(encoding='utf8'), before)

    def test_proxy_confirmation_failure_restores_file(self):
        before = json.loads(self.path.read_text(encoding='utf8'))
        def only_candidate(calls):
            return calls[-1]['slot'] is None   # direct candidate probes pass, proxy check fails
        with self.assertRaises(ValueError):
            set_active(self.path, 'gateway', 'green', 'http://gateway-green:8080',
                       'http://traefik:8080', 'example.test', probe=self.probe(only_candidate),
                       delay=lambda s: None, wait=2)
        # Formatting may change on restore; the configuration itself must be identical.
        self.assertEqual(json.loads(self.path.read_text(encoding='utf8')), before)

    def test_lock_blocks_concurrent_switch(self):
        lock = Path(str(self.path)+'.switch.lock')
        lock.write_text('1', encoding='utf8')
        self.addCleanup(lock.unlink)
        with self.assertRaises(ValueError):
            set_active(self.path, 'gateway', 'green', 'http://gateway-green:8080',
                       'http://traefik:8080', 'example.test', probe=self.probe(), delay=lambda s: None)

    def test_invalid_target_rejected(self):
        with self.assertRaises(ValueError):
            set_active(self.path, 'gateway', 'purple', 'http://gateway-green:8080',
                       'http://traefik:8080', 'example.test', probe=self.probe(), delay=lambda s: None)

    def test_components_match_seed_file(self):
        data = json.loads(SEED.read_text(encoding='utf8'))
        for component, spec in COMPONENTS.items():
            self.assertIn(spec['service'], data['http']['services'])
            self.assertIn(spec['prefix']+'-active-slot', data['http']['middlewares'])
            for slot in ('blue', 'green'):
                self.assertIn(spec['prefix']+'-'+slot+'-slot', data['http']['services'])


if __name__ == '__main__':
    unittest.main()
