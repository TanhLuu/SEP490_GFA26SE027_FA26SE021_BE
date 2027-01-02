"""Static CI contract checks. Does not execute actions, publish images or access the VPS."""
from pathlib import Path
import unittest

import yaml

ROOT = Path(__file__).resolve().parents[2]
WORKFLOWS = ROOT / ".github/workflows"
RUNNER = "ubuntu-24.04"
EXPECTED = {
    "build-images.yml", "service-ci.yml", "deploy-vps.yml", "deployment-ci.yml",
    "backup-image.yml", "demo-data-image.yml", "backend-tests.yml", "fcm-deploy.yml",
    "cleanup-images.yml", "pull-request-checks.yml",
}


class UniqueKeyLoader(yaml.BaseLoader):
    def construct_mapping(self, node, deep=False):
        keys = [self.construct_object(key, deep=deep) for key, _ in node.value]
        if len(keys) != len(set(keys)):
            raise ValueError(f"Duplicate YAML keys at line {node.start_mark.line + 1}")
        return super().construct_mapping(node, deep=deep)


def load(name):
    return yaml.load((WORKFLOWS / name).read_text(encoding="utf-8"), Loader=UniqueKeyLoader)


def steps(workflow, job):
    return workflow["jobs"][job]["steps"]


def step(workflow, job, name):
    return next(s for s in steps(workflow, job) if s.get("name") == name)


class WorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.all = {path.name: load(path.name) for path in WORKFLOWS.glob("*.yml")}
        cls.build = cls.all["build-images.yml"]
        cls.shared = cls.all["service-ci.yml"]
        cls.deploy = cls.all["deploy-vps.yml"]

    def test_expected_workflows_only(self):
        self.assertEqual(set(self.all), EXPECTED)

    def test_every_job_runs_on_github_hosted_ubuntu(self):
        for name, workflow in self.all.items():
            for job_name, job in workflow["jobs"].items():
                if "uses" in job:
                    continue  # reusable workflow call; the called jobs are checked themselves
                with self.subTest(workflow=name, job=job_name):
                    self.assertEqual(job["runs-on"], RUNNER)

    def test_no_github_storage_quota_is_used(self):
        for name in self.all:
            text = (WORKFLOWS / name).read_text(encoding="utf-8")
            with self.subTest(workflow=name):
                for banned in ("actions/upload-artifact", "actions/cache@", "type=gha"):
                    self.assertNotIn(banned, text)

    def test_every_automatic_workflow_can_also_run_by_hand(self):
        for name, workflow in self.all.items():
            if set(workflow["on"]) - {"workflow_call"}:
                with self.subTest(workflow=name):
                    self.assertIn("workflow_dispatch", workflow["on"])

    def test_build_images_triggers_and_manual_inputs(self):
        on = self.build["on"]
        self.assertEqual(on["push"]["branches"], ["main"])
        for path in ("gateway/**", "services/**", "building-blocks/**", "contracts/**",
                     ".github/workflows/service-ci.yml", "deploy/ci/select_images.py"):
            self.assertIn(path, on["push"]["paths"])
        inputs = on["workflow_dispatch"]["inputs"]
        self.assertEqual(inputs["services"]["default"], "changed")
        self.assertEqual(inputs["no_cache"]["type"], "boolean")
        job = self.build["jobs"]["build"]
        self.assertEqual(job["needs"], "select")
        self.assertEqual(job["if"], "needs.select.outputs.has_images == 'true'")
        self.assertEqual(job["strategy"]["matrix"], "${{ fromJSON(needs.select.outputs.matrix) }}")
        self.assertEqual(job["uses"], "./.github/workflows/service-ci.yml")
        self.assertEqual(steps(self.build, "select")[0]["with"]["fetch-depth"], "0")

    def test_an_unpublished_push_is_built_by_the_next_run(self):
        self.assertEqual(self.build["concurrency"]["cancel-in-progress"], "false")
        base = step(self.build, "select", "Find the last fully published push")
        self.assertIn("--status success", base["run"])
        self.assertIn("git merge-base --is-ancestor", base["run"])
        self.assertIn("steps.base.outputs.ref", step(self.build, "select", "Select services")["env"]["BASE_REF"])

    def test_pull_requests_are_checked_but_never_published(self):
        checks = self.all["pull-request-checks.yml"]
        self.assertEqual(checks["on"]["pull_request"]["branches"], ["develop", "main"])
        for path in self.build["on"]["push"]["paths"]:
            self.assertIn(path, checks["on"]["pull_request"]["paths"])
        job = checks["jobs"]["check"]
        self.assertEqual(job["uses"], "./.github/workflows/service-ci.yml")
        self.assertEqual(job["with"]["publish"], "false")
        self.assertTrue(self.shared["jobs"]["image"]["if"].startswith("inputs.publish && "))
        self.assertNotIn("pull_request", self.build["on"])
        self.assertNotIn(checks["name"], self.deploy["on"]["workflow_run"]["workflows"])

    def test_validation_gates_publishing(self):
        self.assertEqual(set(self.shared["on"]), {"workflow_call"})
        image = self.shared["jobs"]["image"]
        self.assertEqual(image["needs"], "validate")
        self.assertEqual(self.shared["jobs"]["validate"]["permissions"], {"contents": "read"})
        self.assertEqual(image["permissions"]["packages"], "write")
        names = [s.get("name") for s in steps(self.shared, "validate")]
        for expected in ("Restore and build Release", "Run unit tests", "Run integration tests",
                         "Install and check AI service", "Run AI unit tests", "Test summary"):
            self.assertIn(expected, names)
        self.assertTrue(all(s.get("continue-on-error") != "true" for s in steps(self.shared, "validate")))
        self.assertIn("pytest", step(self.shared, "validate", "Run AI unit tests")["run"])

    def test_all_existing_service_integration_projects_are_selected(self):
        from select_images import SERVICES, directory
        integration = step(self.shared, "validate", "Run integration tests")
        self.assertEqual(integration["if"], "inputs.service != 'ai'")
        self.assertIn("find", integration["run"])
        self.assertIn("'*IntegrationTests.csproj'", integration["run"])
        self.assertNotIn("case", integration["run"])
        found = []
        for service in SERVICES:
            if service in {"gateway", "ai"}:
                continue
            projects = list((ROOT / directory(service) / "tests").rglob("*IntegrationTests.csproj"))
            self.assertTrue(projects, service)
            found.extend(projects)
        self.assertEqual(len(found), 8)
        ai = step(self.shared, "validate", "Run AI integration tests with isolated PostgreSQL")
        self.assertEqual(ai["if"], "inputs.service == 'ai'")
        self.assertIn("tests/integration -m integration", ai["run"])
        self.assertIn("docker info", ai["run"])

    def test_ephemeral_builders_do_not_depend_on_persistent_runner_names(self):
        for name, workflow in self.all.items():
            for job in workflow["jobs"].values():
                for item in job.get("steps", []):
                    if item.get("uses", "").startswith("docker/setup-buildx-action@"):
                        with self.subTest(workflow=name):
                            options = item.get("with", {})
                            self.assertNotIn("keep-state", options)
                            self.assertNotIn("runner.name", options.get("name", ""))

    def test_image_tags_platform_and_shared_registry_cache(self):
        build = next(s for s in steps(self.shared, "image") if s.get("uses", "").startswith("docker/build-push-action@"))
        self.assertEqual(build["with"]["platforms"], "linux/amd64")
        self.assertEqual(build["with"]["push"], "true")
        self.assertEqual(build["with"]["no-cache"], "${{ inputs.no_cache }}")
        self.assertTrue(build["with"]["cache-from"].startswith("type=registry,"))
        self.assertIn("ignore-error=true", build["with"]["cache-to"])
        meta = next(s for s in steps(self.shared, "image") if s.get("uses", "").startswith("docker/metadata-action@"))
        self.assertEqual(meta["with"]["tags"].splitlines(), [
            "type=ref,event=branch,prefix=branch-", "type=sha,format=long",
            "type=raw,value=latest,enable=${{ github.ref == 'refs/heads/main' }}"])

    def test_cleanup_keeps_build_cache(self):
        tags = self.all["cleanup-images.yml"]["jobs"]["cleanup"]["steps"][0]["with"]["exclude-tags"]
        self.assertIn("buildcache", tags.split(","))

    def test_deploy_vps_follows_successful_builds_and_is_manual(self):
        on = self.deploy["on"]
        self.assertEqual(set(on["workflow_run"]["workflows"]), {"Build Images", "Backup Image"})
        self.assertEqual(on["workflow_run"]["branches"], ["main"])
        self.assertEqual(on["workflow_dispatch"]["inputs"]["action"]["options"], ["update", "restart", "status"])
        self.assertIn("conclusion == 'success'", self.deploy["jobs"]["deploy"]["if"])
        self.assertEqual(self.deploy["concurrency"]["cancel-in-progress"], "false")
        self.assertEqual(self.deploy["permissions"], {"contents": "read"})
        run = step(self.deploy, "deploy", "Run on the VPS")["run"]
        self.assertIn("StrictHostKeyChecking=yes", run)
        self.assertIn("BatchMode=yes", run)
        names = {w["name"] for w in self.all.values()}
        self.assertTrue({"Build Images", "Backup Image"} <= names)

    def test_dockerfile_targets_exist(self):
        from select_images import SERVICES, directory
        for service in SERVICES:
            dockerfile = ROOT / ("gateway/src/BizConnect.Gateway/Dockerfile" if service == "gateway"
                                 else f"{directory(service)}/Dockerfile")
            with self.subTest(service=service):
                self.assertTrue(dockerfile.is_file())
                if service != "ai":
                    self.assertIn(" AS final", dockerfile.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main(verbosity=2)
