"""Unit checks for APK deployment; Docker, SSH and flock are replaced by local functions."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

SCRIPT = Path(__file__).with_name('remote-deploy.sh')
BASH = (str(Path(os.environ.get('ProgramFiles', '')) / 'Git/bin/bash.exe')
        if os.name == 'nt' else shutil.which('bash'))
REVISION = 'a' * 40
FIXTURE = r'''
source "$DEPLOY_SCRIPT"
docker() {
    echo "tag=${BIZCONNECT_IMAGE_TAG:-latest} docker $*" >> "$TEST_DIRECTORY/events"
    case $1 in
        inspect) cat "$TEST_DIRECTORY/current" ;;
        exec) [ "${HTTP_FAIL:-0}" != 1 ] ;;
        compose)
            shift 3
            case $1 in
                ps) echo apk-container ;;
                pull) [ "${PULL_FAIL:-0}" != 1 ] ;;
                up)
                    if [ "${WRONG_IMAGE:-0}" != 1 ]; then
                        echo "${BIZCONNECT_IMAGE_TAG#sha-}" > "$TEST_DIRECTORY/current"
                    fi ;;
            esac ;;
    esac
}
timeout() { shift 2; "$@"; }
flock() {
    echo flock >> "$TEST_DIRECTORY/events"
    if [ "${BUSY:-0}" = 1 ]; then
        if [ "${DEPLOYED_BY_OTHER:-0}" = 1 ]; then
            echo "$EXPECTED_REVISION" > "$TEST_DIRECTORY/current"
        fi
        return 1
    fi
}
main "apk ${REQUEST_REVISION:-$EXPECTED_REVISION}"
'''


class AuditStatusTests(unittest.TestCase):
    def test_only_aggregate_counts_leave_the_host(self):
        lines = """Audit refresh failed for iam-service (null); retained evidence remains available
Audit refresh failed for iam-service sensitive; retained evidence remains available
Insights evidence sync failed for iam-service ; retry on next cycle
Insights evidence sync failed for iam-service sensitive; retry on next cycle
Insights platform evidence sync failed for company-membership-service; retry on next cycle
Insights tenant discovery failed; retained tenant scopes will be retried
Audit refresh failed for other-service sensitive; retained evidence remains available
"""
        result = subprocess.run([BASH, '-c', 'source "$DEPLOY_SCRIPT"; audit_counts'],
                                env=dict(os.environ, DEPLOY_SCRIPT=SCRIPT.as_posix()),
                                input=lines, text=True, capture_output=True, check=True)
        self.assertEqual(len(result.stdout.splitlines()), 4)
        self.assertIn('iam-service refresh=2 platform_refresh=1 platform_worker=1 evidence_worker=1', result.stdout)
        for name in ('company-membership-service', 'platform-tenant-service'):
            self.assertIn(name + ' refresh=0 platform_refresh=0 platform_worker=1', result.stdout)
        self.assertNotIn('sensitive', result.stdout + result.stderr)
        self.assertNotIn('other-service', result.stdout)


class RemoteApkDeployTests(unittest.TestCase):
    def run_case(self, *, current='b' * 40, **extra):
        with tempfile.TemporaryDirectory(prefix='apk-deploy-unit-') as directory:
            root = Path(directory)
            (root / 'current').write_text(current)
            env = dict(os.environ, DEPLOY_SCRIPT=SCRIPT.as_posix(), TEST_DIRECTORY=root.as_posix(),
                       EXPECTED_REVISION=REVISION, BIZCONNECT_DEPLOY_LOCK=(root / 'lock').as_posix(),
                       BIZCONNECT_DEPLOY_LOCK_WAIT='0', **extra)
            env.pop('SSH_ORIGINAL_COMMAND', None)
            result = subprocess.run([BASH, '-c', FIXTURE], env=env, capture_output=True, text=True, timeout=15)
            events = (root / 'events').read_text() if (root / 'events').exists() else ''
            return result, events

    def test_matching_served_revision_skips_lock_and_recreation(self):
        result, events = self.run_case(current=REVISION)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn('already available', result.stdout)
        self.assertNotIn('flock', events)
        self.assertNotIn(' pull ', events)
        self.assertNotIn(' up ', events)

    def test_only_apk_is_pulled_and_recreated_with_the_exact_commit_tag(self):
        result, events = self.run_case()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(f'tag=sha-{REVISION} docker compose', events)
        self.assertIn('pull -q apk', events)
        self.assertIn('up -d --pull never --no-deps --wait --wait-timeout 60 apk', events)
        self.assertNotIn('git ', events)
        self.assertNotIn('gateway', events)
        self.assertIn('update complete', result.stdout)

    def test_other_deployer_may_finish_apk_while_still_holding_the_lock(self):
        result, events = self.run_case(BUSY='1', DEPLOYED_BY_OTHER='1')
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn('became available during another deploy', result.stdout)
        self.assertNotIn(' pull ', events)
        self.assertNotIn(' up ', events)

    def test_busy_lock_is_not_success_when_requested_apk_is_missing(self):
        result, events = self.run_case(BUSY='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('requested APK is not available', result.stderr)
        self.assertNotIn(' up ', events)

    def test_failed_pull_does_not_recreate_the_current_apk(self):
        result, events = self.run_case(PULL_FAIL='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('APK image pull failed', result.stderr)
        self.assertNotIn(' up ', events)

    def test_wrong_revision_after_recreation_fails_verification(self):
        result, _ = self.run_case(WRONG_IMAGE='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('revision is not available over HTTP', result.stderr)

    def test_matching_label_without_http_availability_is_not_success(self):
        result, events = self.run_case(current=REVISION, HTTP_FAIL='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('wget -T 10 -q --spider', events)

    def test_invalid_or_extra_command_arguments_cannot_invoke_docker(self):
        for revision in ('latest', REVISION.upper(), REVISION + ' extra'):
            with self.subTest(revision=revision):
                result, events = self.run_case(REQUEST_REVISION=revision)
                self.assertNotEqual(result.returncode, 0)
                self.assertEqual(events, '')


if __name__ == '__main__':
    unittest.main()
