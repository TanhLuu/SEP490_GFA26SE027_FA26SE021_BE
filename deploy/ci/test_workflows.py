"""Validate CI gates without starting Actions jobs, databases or containers."""
from pathlib import Path
import unittest
import yaml

ROOT=Path(__file__).resolve().parents[2]
WORKFLOWS=ROOT/'.github/workflows'


def workflows():
    return {p.name:yaml.load(p.read_text(encoding='utf8'),Loader=yaml.BaseLoader) for p in WORKFLOWS.glob('*.yml')}


class WorkflowTests(unittest.TestCase):
    def test_broker_recovery_fixture_is_executed_not_only_skipped_by_regular_suites(self):
        workflow=workflows()['notification-broker-ci.yml']
        step=next(s for s in workflow['jobs']['recovery']['steps'] if 'run_notification_broker_tests.py --authorized' in s.get('run',''))
        self.assertNotEqual(step.get('continue-on-error'),'true')
        runner=(ROOT/'deploy/ci/run_notification_broker_tests.py').read_text(encoding='utf8')
        self.assertIn('NotificationBrokerTests',runner)
        self.assertIn('NotificationOutboxBrokerTests',runner)
        self.assertIn("'--host','127.0.0.1'",runner)
        self.assertIn("set(OUT.glob('*.trx'))-previous_results",runner)

    def test_load_harness_uses_real_k6_and_billing_runs_in_backend_matrix(self):
        workflow=workflows()['tools-ci.yml']
        steps=workflow['jobs']['regression']['steps']
        extract=next(s for s in steps if 'docker cp' in s.get('run',''))
        self.assertIn('grafana/k6:2.3.0',extract['run'])
        self.assertIn('K6_TEST_BINARY=',extract['run'])
        tests=next(s for s in steps if 'tests/load/test_harness.py' in s.get('run',''))
        self.assertNotEqual(tests.get('continue-on-error'),'true')
        billing=next(x for x in workflows()['backend-ci.yml']['jobs']['validate']['strategy']['matrix']['include'] if x['name']=='Billing')
        self.assertEqual(billing['test'],'true')

    def test_legacy_formatting_remains_visible_without_blocking_functional_checks(self):
        found=0
        for name,workflow in workflows().items():
            for job in workflow['jobs'].values():
                for step in job.get('steps',[]):
                    command=step.get('run','')
                    if 'dotnet format' in command:
                        found+=1
                        self.assertEqual(step.get('continue-on-error'),'true',name)
                        self.assertIn('--verify-no-changes',command,name)
                    if 'dotnet test' in command or 'dotnet build' in command or 'python -m pytest' in command:
                        self.assertNotEqual(step.get('continue-on-error'),'true',name)
        self.assertGreater(found,0)

    def test_python_correctness_is_a_blocking_gate_and_style_still_runs(self):
        workflow=workflows()['ai-ci.yml'];steps=workflow['jobs']['test']['steps']
        checks=[step for step in steps if 'ruff check' in step.get('run','')]
        self.assertEqual(len(checks),2)
        fatal=next(step for step in checks if '--select E9,F63,F7,F82' in step['run'])
        self.assertNotEqual(fatal.get('continue-on-error'),'true')
        self.assertEqual(next(step for step in checks if step is not fatal).get('continue-on-error'),'true')
        self.assertTrue(all('--output-format github' in step['run'] for step in checks))

    def test_working_branch_triggers_existing_branch_filtered_workflows(self):
        for name,workflow in workflows().items():
            branches=workflow.get('on',{}).get('push',{}).get('branches')
            if branches is not None:self.assertIn('feature/capstone-completion',branches,name)

    def test_shared_tenancy_changes_trigger_dotnet_service_workflows(self):
        for name,workflow in workflows().items():
            if name in ('backend-ci.yml','redis-ci.yml','ai-ci.yml'):continue
            for event in ('push','pull_request'):
                paths=workflow['on'][event].get('paths',[])
                self.assertIn('Directory.Build.targets',paths,name)
                self.assertIn('building-blocks/**',paths,name)

    def test_b2b_ci_runs_the_complete_postgres_and_redis_fixture(self):
        for name in ('b2b-networking-ci.yml','backend-ci.yml'):
            for event in ('push','pull_request'):
                self.assertIn('deploy/ci/**',workflows()[name]['on'][event]['paths'])
            steps=[step for job in workflows()[name]['jobs'].values() for step in job.get('steps',[])]
            runner=next(step for step in steps if 'deploy/ci/run_b2b_tests.py --authorized' in step.get('run',''))
            self.assertNotEqual(runner.get('continue-on-error'),'true',name)
            self.assertNotIn('--filter',runner['run'],name)
            if name=='backend-ci.yml':self.assertEqual(runner['if'],"matrix.name == 'B2B'")


if __name__=='__main__':unittest.main()
