"""Exercise deployment orchestration with Bash functions replacing Docker/Git."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

SCRIPT = Path(__file__).with_name('deploy.sh')
BASH = (str(Path(os.environ.get('ProgramFiles', '')) / 'Git/bin/bash.exe')
        if os.name == 'nt' else shutil.which('bash'))
FIXTURE = r'''
source "$DEPLOY_SCRIPT"
declare -A images=([gateway-blue]=old [gateway-green]=old [web-blue]=old [web-green]=old)
latest=old
git() { echo git >> "$REPO_DIR/events"; }
container_image_id() { echo "${images[$1]:-}"; }
digest_ref() { if [ "${NO_DIGEST:-}" != 1 ]; then echo "ghcr.io/test/image@sha256:$1"; fi; }
image_id() { echo "$latest"; }
docker() { echo "docker $*" >> "$REPO_DIR/events"; }
wait_healthy() { return 0; }
routing_run() {
    if [ "$1" = status ]; then printf 'gateway=blue\nweb=blue\n'; return; fi
    echo "switch $*" >> "$REPO_DIR/events"
    [ "${SWITCH_FAIL:-}" != 1 ]
}
pull_images() {
    echo "compose pull" >> "$REPO_DIR/events"
    [ "$(pin_get GATEWAY_BLUE_IMAGE)" = ghcr.io/test/image@sha256:old ] || exit 90
    # Simulate a stalled registry: timeout(1) reports 124 and nothing new arrives.
    if [ "${PULL_STALL:-}" = 1 ]; then return 124; fi
    latest=new
}
pull_image() {
    echo "pull $1" >> "$REPO_DIR/events"
    if [ "${PULL_STALL:-}" = 1 ]; then return 124; fi
}
compose() {
    echo "compose $*" >> "$REPO_DIR/events"
    if [ "$1" = config ]; then
        printf 'demo-config\npostgres\ngateway-blue\ngateway-green\nweb-blue\nweb-green\ntraefik\n'
    elif [ "$1" = up ]; then
        # Any up without --no-recreate may only include the idle slot explicitly.
        case " $* " in *' --no-recreate '*) return ;; esac
        local service
        for service in "${@:2}"; do
            case $service in
                gateway-blue|web-blue) exit 91 ;;
                gateway-green|web-green) images[$service]=new ;;
            esac
        done
    fi
}
cmd_update
'''


class DeployTests(unittest.TestCase):
    def run_bash(self, commands, **extra):
        with tempfile.TemporaryDirectory(prefix='deploy-test-') as directory:
            root = Path(directory)
            (root / 'deploy').mkdir()
            (root / 'deploy/server.conf').write_text(
                'BIZCONNECT_REGISTRY=ghcr.io/test\nBIZCONNECT_IMAGE_TAG=latest\n')
            (root / '.env').write_text('UNRELATED_SETTING=preserve\n')
            env = dict(os.environ, BIZCONNECT_REPO_DIR=root.as_posix(),
                       DEPLOY_SCRIPT=SCRIPT.as_posix(), BIZCONNECT_DOMAIN='example.test', **extra)
            # Do not let operator slot overrides contaminate the fixture.
            for component in ('GATEWAY', 'WEB'):
                for slot in ('BLUE', 'GREEN'):
                    env.pop(f'{component}_{slot}_IMAGE', None)
            result = subprocess.run([BASH, '-c', commands], env=env, capture_output=True, text=True)
            return result, (root / '.env').read_text(), (root / 'events').read_text() if (root / 'events').exists() else ''

    def test_update_pins_old_image_before_pull_and_updates_only_idle(self):
        result, pins, events = self.run_bash(FIXTURE)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn('GATEWAY_BLUE_IMAGE=ghcr.io/test/image@sha256:old', pins)
        self.assertIn('WEB_BLUE_IMAGE=ghcr.io/test/image@sha256:old', pins)
        self.assertIn('GATEWAY_GREEN_IMAGE=ghcr.io/test/image@sha256:ghcr.io/test/bizconnect-gateway:latest', pins)
        self.assertIn('UNRELATED_SETTING=preserve', pins)
        self.assertIn('compose up -d --pull missing --no-deps demo-config postgres traefik', events)

    def test_every_compose_up_skips_unbounded_pulls(self):
        # pull_policy: always would otherwise re-download inside `up` with no deadline.
        result, _, events = self.run_bash(FIXTURE)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        ups = [line for line in events.splitlines() if line.startswith('compose up')]
        self.assertTrue(ups)
        self.assertTrue(all('--pull missing' in line for line in ups), ups)

    def test_web_only_does_not_update_backend_or_gateway(self):
        result, pins, events = self.run_bash(FIXTURE.replace('cmd_update', 'latest=new; cmd_web'))
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn('switch set-active --component web', events)
        self.assertNotIn('gateway', events)
        self.assertNotIn('GATEWAY_', pins)
        self.assertNotIn('compose pull', events)
        self.assertNotIn('git', events)

    def test_refresh_excludes_infrastructure_and_slots(self):
        result, _, events = self.run_bash(r'''
source "$DEPLOY_SCRIPT"
compose() { printf '%s\n' postgres redis-cache gateway-blue web-green ai-service apk platform-tenant-service; }
run_timeout() { echo "$*" > "$REPO_DIR/events"; }
pull_images
''')
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertTrue(events.strip().endswith('pull -q ai-service apk platform-tenant-service'), events)

    def test_initialization_retries_only_for_unhealthy_dependencies(self):
        commands = r'''
source "$DEPLOY_SCRIPT"
sleep() { :; }
count=0
compose() {
    if [ "$1" = ps ]; then echo "$HEALTH"; return; fi
    echo attempt >> "$REPO_DIR/events"
    count=$((count+1))
    [ "$count" -ge "$READY_AT" ]
}
initialize_stack
'''
        for health, ready, attempts, success in [('unhealthy', '2', 2, True),
                                                  ('Up 2 seconds (health: starting)', '2', 2, True),
                                                  ('Restarting (1)', '2', 2, True),
                                                  ('unhealthy', '4', 3, False),
                                                  ('healthy', '2', 1, False)]:
            with self.subTest(health=health, ready=ready):
                result, _, events = self.run_bash(commands, HEALTH=health, READY_AT=ready)
                self.assertEqual(events.count('attempt'), attempts)
                self.assertEqual(result.returncode == 0, success)

    def test_stalled_pull_finishes_run_and_keeps_serving_slots(self):
        result, pins, events = self.run_bash(FIXTURE, PULL_STALL='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertNotIn('compose up', events)
        output = result.stdout + result.stderr
        self.assertIn('image pull exceeded', output)
        # The run must end (lock released) and never switch to an image it could not get.
        self.assertNotIn('switch set-active', events)
        self.assertIn('GATEWAY_BLUE_IMAGE=ghcr.io/test/image@sha256:old', pins)
        self.assertIn('WEB_BLUE_IMAGE=ghcr.io/test/image@sha256:old', pins)
        self.assertNotIn('GATEWAY_GREEN_IMAGE=ghcr.io/test/image@sha256:ghcr.io', pins)

    def test_pull_timeout_wrapper_stops_a_hung_command(self):
        commands = r'''
source "$DEPLOY_SCRIPT"
PULL_TIMEOUT=1
start=$(date +%s)
rc=0
run_timeout "$PULL_TIMEOUT" sleep 30 || rc=$?   # deploy.sh enables set -e
echo "rc=$rc elapsed=$(( $(date +%s) - start ))"
'''
        result, _, _ = self.run_bash(commands)
        self.assertIn('rc=124', result.stdout, result.stdout + result.stderr)
        elapsed = int(result.stdout.split('elapsed=')[1].split()[0])
        self.assertLess(elapsed, 10)

    def test_missing_digest_aborts_before_pull_or_recreation(self):
        result, _, events = self.run_bash(FIXTURE, NO_DIGEST='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertNotIn('compose pull', events)
        self.assertNotIn('compose up', events)

    def test_switch_failure_keeps_old_slot_pinned(self):
        result, pins, _ = self.run_bash(FIXTURE, SWITCH_FAIL='1')
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('GATEWAY_BLUE_IMAGE=ghcr.io/test/image@sha256:old', pins)
        self.assertIn('WEB_BLUE_IMAGE=ghcr.io/test/image@sha256:old', pins)

    def test_environment_configuration_precedes_file(self):
        result, _, _ = self.run_bash('source "$DEPLOY_SCRIPT"; conf_get BIZCONNECT_REGISTRY',
                                     BIZCONNECT_REGISTRY='ghcr.io/exported')
        self.assertEqual(result.stdout, 'ghcr.io/exported')
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_routing_uses_effective_compose_project(self):
        commands = r'''
source "$DEPLOY_SCRIPT"
compose() { printf '{\n  "name": "custom_project",\n  "services": {}\n}\n'; }
docker() { printf '%s\n' "$*"; }
routing_run status --file /etc/traefik/dynamic/active.yml
'''
        result, _, _ = self.run_bash(commands)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn('--network custom_project_default', result.stdout)
        self.assertIn('custom_project_traefik-dynamic:', result.stdout)


if __name__ == '__main__':
    unittest.main()
