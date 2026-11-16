"""Static CI contract checks. Does not execute actions, publish images or access DBs."""
from itertools import combinations
from pathlib import Path
import fnmatch
import unittest

import yaml

ROOT = Path(__file__).resolve().parents[2]
WORKFLOWS = ROOT / ".github/workflows"
SERVICES = {
    "iam": "IAM",
    "platform-tenant": "PlatformTenant",
    "company-membership": "CompanyMembership",
    "billing-payment": "BillingPayment",
    "community-event": "CommunityEvent",
    "b2b-networking": "B2BNetworking",
    "notification": "Notification",
    "insights-audit": "InsightsAudit",
    "gateway": "Gateway",
    "ai": None,
}


class UniqueKeyLoader(yaml.BaseLoader):
    def construct_mapping(self, node, deep=False):
        keys = [self.construct_object(key, deep=deep) for key, _ in node.value]
        if len(keys) != len(set(keys)):
            raise ValueError(f"Duplicate YAML keys at line {node.start_mark.line + 1}")
        return super().construct_mapping(node, deep=deep)


def load(name):
    return yaml.load((WORKFLOWS / name).read_text(encoding="utf-8"), Loader=UniqueKeyLoader)


def directory(service):
    return "gateway" if service == "gateway" else f"services/{service}-service"


class WorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.callers = {service: load(f"{service}-ci.yml") for service in SERVICES}
        cls.shared = load("service-ci.yml")
        cls.backend = load("backend-ci.yml")

    def test_yaml_and_expected_workflows(self):
        expected = {f"{service}-ci.yml" for service in SERVICES} | {"service-ci.yml", "backend-ci.yml"}
        self.assertEqual({path.name for path in WORKFLOWS.glob("*.yml")}, expected)
        for name in expected:
            with self.subTest(workflow=name):
                self.assertTrue(load(name)["jobs"])

    def test_only_branch_push_and_manual_triggers(self):
        for service, workflow in self.callers.items():
            with self.subTest(service=service):
                self.assertEqual(set(workflow["on"]), {"push", "workflow_dispatch"})
                self.assertEqual(workflow["on"]["push"]["branches"], ["**"])
                self.assertNotIn("tags", workflow["on"]["push"])
                self.assertEqual(workflow["on"]["push"]["paths"], [f"{directory(service)}/**", f".github/workflows/{service}-ci.yml"])
                self.assertEqual(workflow["concurrency"]["cancel-in-progress"], "true")
                self.assertIn("github.ref", workflow["concurrency"]["group"])

    def test_selection_for_single_multiple_and_unrelated_changes(self):
        scenarios = []
        for service in SERVICES:
            scenarios.extend([
                ([f"{directory(service)}/src/nested/Changed.cs"], {service}),
                ([f".github/workflows/{service}-ci.yml"], {service}),
            ])
        for first, second in combinations(SERVICES, 2):
            # Also models a file moved between two service directories.
            scenarios.append(([f"{directory(first)}/deleted.cs", f"{directory(second)}/added.cs"], {first, second}))
        for path in ("docs/readme.md", "tests/README.md", "tests/shared/UnitCase.cs", "tests/requirements-python.txt", "contracts/grpc/iam/v1/account_service.proto", "building-blocks/Redis/RedisRuntime.cs", "Directory.Build.props", "Directory.Build.targets", ".dockerignore", "deploy/postgres/init/init.sql", ".github/workflows/backend-ci.yml", ".github/workflows/service-ci.yml", "tests/integration/run-integration.ps1"):
            scenarios.append(([path], set()))
        scenarios.append(([], set()))
        for paths, expected in scenarios:
            with self.subTest(paths=paths):
                actual = {service for service, workflow in self.callers.items() if any(fnmatch.fnmatchcase(path, pattern) for path in paths for pattern in workflow["on"]["push"]["paths"])}
                self.assertEqual(actual, expected)

    def test_callers_select_their_own_solution_and_unit_project(self):
        for service, name in SERVICES.items():
            with self.subTest(service=service):
                jobs = self.callers[service]["jobs"]
                self.assertEqual(set(jobs), {"ci"})
                self.assertEqual(jobs["ci"]["uses"], "./.github/workflows/service-ci.yml")
                inputs = jobs["ci"]["with"]
                self.assertEqual(inputs["service"], service)
                if service == "ai":
                    self.assertEqual(set(inputs), {"service"})
                    continue
                solution = f"{directory(service)}/BizConnect.{name}.sln"
                self.assertEqual(inputs["solution"], solution)
                self.assertTrue((ROOT / solution).is_file())
                if service == "gateway":
                    self.assertNotIn("unit_project", inputs)
                else:
                    project = f"{directory(service)}/tests/BizConnect.{name}.UnitTests/BizConnect.{name}.UnitTests.csproj"
                    self.assertEqual(inputs["unit_project"], project)
                    self.assertTrue((ROOT / project).is_file())

    def test_validation_gates_publishing(self):
        self.assertEqual(set(self.shared["on"]), {"workflow_call"})
        self.assertEqual(set(self.shared["jobs"]), {"validate", "image"})
        image = self.shared["jobs"]["image"]
        self.assertEqual(image["needs"], "validate")
        self.assertEqual(image["if"], "(github.event_name == 'push' || github.event_name == 'workflow_dispatch') && startsWith(github.ref, 'refs/heads/')")
        steps = self.shared["jobs"]["validate"]["steps"]
        names = [step.get("name") for step in steps]
        integration = next(step for step in steps if step.get("name") == "Integration tests for this service")
        self.assertGreater(names.index(integration["name"]), names.index("Unit tests"))
        self.assertGreater(names.index(integration["name"]), names.index("AI Unit tests"))
        self.assertNotIn("if", integration)
        self.assertIn("Service = $env:SERVICE", integration["run"])
        self.assertIn("NoBuild = $true", integration["run"])
        self.assertTrue(all(step.get("continue-on-error") != "true" for step in steps))
        upload = next(step for step in steps if step.get("uses", "").startswith("actions/upload-artifact@"))
        self.assertEqual(upload["if"], "always()")

    def test_only_image_job_has_package_write(self):
        self.assertEqual(self.shared["jobs"]["validate"]["permissions"], {"contents": "read"})
        self.assertEqual(self.shared["jobs"]["image"]["permissions"]["packages"], "write")
        for workflow in self.callers.values():
            self.assertEqual(workflow["permissions"]["packages"], "write")
        self.assertEqual(self.backend["permissions"], {"contents": "read"})

    def test_image_is_amd64_and_tags_are_separated(self):
        steps = self.shared["jobs"]["image"]["steps"]
        build = next(step for step in steps if step.get("uses", "").startswith("docker/build-push-action@"))
        self.assertEqual(build["with"]["platforms"], "linux/amd64")
        self.assertEqual(build["with"]["push"], "true")
        meta = next(step for step in steps if step.get("uses", "").startswith("docker/metadata-action@"))
        self.assertEqual(meta["with"]["flavor"], "latest=false")
        self.assertEqual(meta["with"]["tags"].splitlines(), ["type=ref,event=branch,prefix=branch-", "type=sha,format=long", "type=raw,value=latest,enable=${{ github.ref == 'refs/heads/main' }}"])
        for workflow in WORKFLOWS.glob("*.yml"):
            self.assertNotIn("linux/arm64", workflow.read_text(encoding="utf-8"))

    def test_dockerfile_targets_exist(self):
        for service in SERVICES:
            with self.subTest(service=service):
                dockerfile = ROOT / ("gateway/src/BizConnect.Gateway/Dockerfile" if service == "gateway" else f"{directory(service)}/Dockerfile")
                text = dockerfile.read_text(encoding="utf-8")
                if service != "ai":
                    self.assertIn(" AS final", text)
                self.assertTrue(dockerfile.is_file())

    def test_full_backend_is_manual_without_duplicate_image_job(self):
        self.assertEqual(set(self.backend["on"]), {"workflow_dispatch"})
        self.assertEqual(set(self.backend["jobs"]), {"validate", "integration"})
        self.assertEqual(self.backend["jobs"]["integration"]["needs"], "validate")


if __name__ == "__main__":
    unittest.main(verbosity=2)
