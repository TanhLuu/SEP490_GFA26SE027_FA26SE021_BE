"""Catalog regression checks with an in-memory API; never contacts services or runs a seed."""
import copy
import importlib.util
from pathlib import Path
import sys
from types import SimpleNamespace
import unittest
from unittest.mock import patch


class CatalogApi:
    def __init__(self):
        self.providers, self.models, self.created_plans = [], [], []
        self.provider_writes, self.saved_state = [], []
        self.catalog = None

    def get(self, path):
        if path.endswith('/providers'):
            return copy.deepcopy(self.providers)
        if path.endswith('/models'):
            return copy.deepcopy(self.models)
        if path.endswith('/features'):
            return [{'code': code} for code in self.catalog.FEATURES]
        if path.endswith('/quotas'):
            return [{'code': code} for code in self.catalog.QUOTAS]
        if path.endswith('/plans'):
            return copy.deepcopy(self.created_plans)
        if '/plans/' in path:
            return {'versions': [{'effectiveTo': None, 'planVersionId': 'version-' + path.rsplit('/', 1)[-1]}]}
        raise AssertionError(path)

    def put(self, path, body):
        code = path.rsplit('/', 1)[-1]
        if '/providers/' in path:
            self.provider_writes.append(copy.deepcopy(body))
            self.providers.append(dict(body, code=code, id='provider-' + code))
        elif '/models/' in path:
            provider = next(p for p in self.providers if p['code'] == body['providerCode'])
            self.models.append(dict(body, code=code, providerId=provider['id']))
        else:
            raise AssertionError(path)

    def post(self, path, body):
        if not path.endswith('/plans'):
            raise AssertionError(path)
        plan = dict(copy.deepcopy(body), planId=body['code'])
        self.created_plans.append(plan)
        return copy.deepcopy(plan)


class TestCatalog(unittest.TestCase):
    def setUp(self):
        self.client = CatalogApi()
        dependencies = {
            'api': SimpleNamespace(sa=lambda: self.client, items=lambda value: value),
            'config': SimpleNamespace(OLLAMA_URL='http://localhost:11434/v1', CHAT_MODEL='qwen2.5:3b',
                                      EMBED_MODEL='qwen3-embedding:0.6b'),
            'state': SimpleNamespace(put=lambda *args: self.client.saved_state.append(args)),
        }
        spec = importlib.util.spec_from_file_location('demo_catalog_checks', Path(__file__).parents[1] / 'catalog.py')
        self.catalog = importlib.util.module_from_spec(spec)
        with patch.dict(sys.modules, dependencies):
            spec.loader.exec_module(self.catalog)
        self.client.catalog = self.catalog

    def test_new_plans_contain_business_allowances(self):
        self.catalog.plans()
        self.assertEqual(len(self.client.created_plans), 2)
        for plan in self.client.created_plans:
            configuration = plan['configuration']
            limits = {q['code']: q['limitValue'] for f in configuration['features'] for q in f['quotas']}
            self.assertEqual(set(limits), {'ACTIVE_MEMBERS', 'EVENTS_PER_MONTH', 'AI_ANALYSES_PER_MONTH'})
            self.assertIn('AI_ACCESS', {f['code'] for f in configuration['features']})
        self.assertEqual(self.client.provider_writes, [])

    def test_rerun_does_not_change_existing_paid_plan_versions(self):
        self.catalog.plans()
        original = copy.deepcopy(self.client.created_plans)
        self.catalog.plans()
        self.assertEqual(self.client.created_plans, original)

    def test_catalog_saves_its_state_once(self):
        self.catalog.plans()
        self.assertEqual(len(self.client.saved_state), 1)


if __name__ == '__main__':
    unittest.main()
