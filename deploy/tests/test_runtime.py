"""Offline startup checks: no containers, model downloads or database writes."""
import importlib.util
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock, patch
from uuid import uuid4

REPO = Path(__file__).resolve().parents[2]
SHELL = os.environ.get("COMPOSE_TEST_SHELL") or shutil.which("sh")


@unittest.skipUnless(SHELL, "A POSIX shell is required")
class StartupScripts(unittest.TestCase):
    def setUp(self):
        scratch = REPO / ".artifacts" / "compose-tests"
        scratch.mkdir(parents=True, exist_ok=True)
        self.directory = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)

    def run_script(self, script, variables, functions=""):
        environment = dict(os.environ)
        environment.update({key: str(value) for key, value in variables.items()})
        return subprocess.run([SHELL, "-c", functions + '\n. "' + (REPO / script).as_posix() + '"'],
                              env=environment, capture_output=True, text=True, timeout=10)

    def grafana(self, path):
        return self.run_script("deploy/observability/start-grafana.sh",
                               {"GF_SECURITY_ADMIN_PASSWORD__FILE": path.as_posix()},
                               'exec() { printf "GRAFANA_STARTED\\n"; }')

    def test_grafana_generates_once_without_logging_password(self):
        path = self.root / ".secrets" / "admin-password"
        result = self.grafana(path)
        self.assertEqual(result.returncode, 0, result.stderr)
        password = path.read_text().strip()
        self.assertRegex(password, r"^[a-f0-9]{64}$")
        self.assertNotIn(password, result.stdout + result.stderr)
        before = path.read_bytes()
        self.assertEqual(self.grafana(path).returncode, 0)
        self.assertEqual(path.read_bytes(), before)
        if os.name != "nt":
            self.assertEqual(path.stat().st_mode & 0o777, 0o600)

    def test_grafana_retains_operator_password(self):
        path = self.root / "operator-password"
        path.write_text("existing-test-password\n")
        self.assertEqual(self.grafana(path).returncode, 0)
        self.assertEqual(path.read_text(), "existing-test-password\n")

    def test_grafana_rejects_empty_file(self):
        path = self.root / "empty"
        path.touch()
        result = self.grafana(path)
        self.assertNotEqual(result.returncode, 0)
        self.assertNotIn("GRAFANA_STARTED", result.stdout)
        self.assertEqual(path.read_bytes(), b"")

    def models(self, failed=""):
        functions = '''
ollama() {
    model_file=$(printf '%s' "$2" | tr ':' '_')
    case "$1" in
        show) [ -f "$MOCK_MODEL_STATE/$model_file" ] ;;
        pull)
            printf '%s\\n' "$2" >> "$MOCK_MODEL_STATE/pulls"
            [ "$2" != "$MOCK_MODEL_FAILURE" ] || return 23
            touch "$MOCK_MODEL_STATE/$model_file"
            ;;
        create) ;;
        *) return 2 ;;
    esac
}
'''
        return self.run_script("deploy/ollama/pull-models.sh",
                               {"MOCK_MODEL_STATE": self.root.as_posix(), "MOCK_MODEL_FAILURE": failed}, functions)

    def test_models_download_both_and_reuse_existing_weights(self):
        first = self.models()
        self.assertEqual(first.returncode, 0, first.stderr)
        pulls = self.root / "pulls"
        self.assertEqual(pulls.read_text().splitlines(), ["qwen2.5:3b", "qwen3-embedding:0.6b"])
        self.assertEqual(self.models().returncode, 0)
        self.assertEqual(pulls.read_text().splitlines(), ["qwen2.5:3b", "qwen3-embedding:0.6b"])

    def test_model_failure_prevents_success(self):
        result = self.models("qwen2.5:3b")
        self.assertEqual(result.returncode, 23)
        self.assertFalse((self.root / "qwen3-embedding_0.6b").exists())

    def k6(self, **variables):
        defaults = {"TEST_NUMBER": "1", "TEST_PROFILE": "", "TESTID": "test-unique",
                    "K6_RESULTS_DIR": self.root.as_posix(), "MOCK_K6_EXIT": "0"}
        defaults.update(variables)
        functions = '''
exec() {
    printf 'EXEC'; printf '|%s' "$@"; printf '\\nPROFILE=%s\\n' "$TEST_PROFILE"
    printf '{}\\n' > "$SUMMARY_PATH"
    return "$MOCK_K6_EXIT"
}
'''
        return self.run_script("tests/loadtests/run-container.sh", defaults, functions)

    def test_k6_defaults_to_small_verification_and_remote_write(self):
        result = self.k6()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("PROFILE=verify", result.stdout)
        self.assertIn("|experimental-prometheus-rw|/opt/loadtests/01-smoke-test.js", result.stdout)
        self.assertTrue((self.root / "test-unique.summary.json").exists())

    def test_k6_rejects_legacy_tests_and_path_traversal(self):
        for number in ("5", "6", "7", "invalid"):
            with self.subTest(number=number):
                result = self.k6(TEST_NUMBER=number)
                self.assertEqual(result.returncode, 2)
                self.assertNotIn("EXEC|", result.stdout)
        result = self.k6(TESTID="../outside")
        self.assertEqual(result.returncode, 2)
        self.assertNotIn("EXEC|", result.stdout)

    def test_k6_preserves_existing_evidence(self):
        path = self.root / "test-unique.summary.json"
        path.write_text("original evidence")
        self.assertEqual(self.k6().returncode, 2)
        self.assertEqual(path.read_text(), "original evidence")

    def test_k6_propagates_failure(self):
        self.assertEqual(self.k6(MOCK_K6_EXIT="99").returncode, 99)


class CatalogBootstrap(unittest.IsolatedAsyncioTestCase):
    async def invoke(self, *, existing=False, enabled="true"):
        spec = importlib.util.spec_from_file_location("bootstrap_catalog", REPO / "deploy/ollama/bootstrap-catalog.py")
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        session = MagicMock()
        session.__aenter__ = AsyncMock(return_value=session)
        session.__aexit__ = AsyncMock(return_value=False)
        session.begin.return_value = session
        session.execute = AsyncMock()
        session.scalar = AsyncMock(return_value=uuid4() if existing else None)
        session.flush = AsyncMock(side_effect=lambda: setattr(session.add.call_args.args[0], "id", uuid4()))
        database = SimpleNamespace(sessions=lambda: session, close=AsyncMock())
        settings = SimpleNamespace(connection_string=SimpleNamespace(get_secret_value=lambda: "unused-test-url"))
        migration = AsyncMock()
        with patch.dict(os.environ, {"AI_BOOTSTRAP_LOCAL_MODELS": enabled}), \
                patch.object(module, "Settings", return_value=settings), \
                patch.object(module, "Database", return_value=database), \
                patch.object(module, "initialize_database", migration):
            await module.bootstrap()
        return session, database, migration

    async def test_empty_catalog_registers_docker_provider_and_both_models(self):
        session, database, _ = await self.invoke()
        provider = session.add.call_args.args[0]
        self.assertEqual(provider.base_url, "http://ollama:11434/v1")
        self.assertTrue(provider.is_enabled)
        models = session.add_all.call_args.args[0]
        self.assertEqual({(model.provider_model_name, model.model_kind) for model in models},
                         {("qwen2.5:3b", "CHAT"), ("qwen3-embedding:0.6b", "EMBEDDING")})
        self.assertTrue(all(model.provider_id == provider.id and model.is_enabled for model in models))
        database.close.assert_awaited_once()

    async def test_existing_catalog_is_not_changed(self):
        session, database, _ = await self.invoke(existing=True)
        session.add.assert_not_called()
        session.add_all.assert_not_called()
        session.flush.assert_not_awaited()
        database.close.assert_awaited_once()

    async def test_disabled_bootstrap_does_not_migrate_or_write(self):
        session, database, migration = await self.invoke(enabled="false")
        migration.assert_not_awaited()
        session.execute.assert_not_awaited()
        database.close.assert_not_awaited()


class AiMetricsEndpoint(unittest.TestCase):
    def test_development_opt_in_does_not_allow_production_or_other_http_hosts(self):
        from app import observability
        cases = [
            ("Development", "http://127.0.0.1:9090/api/v1/otlp/v1/metrics", "false", True),
            ("Development", "http://prometheus:9090/api/v1/otlp/v1/metrics", "true", True),
            ("Development", "http://prometheus:9090/api/v1/otlp/v1/metrics", "false", False),
            ("Production", "http://prometheus:9090/api/v1/otlp/v1/metrics", "true", False),
            ("Production", "http://127.0.0.1:9090/api/v1/otlp/v1/metrics", "true", False),
            ("Development", "http://other-host:9090/api/v1/otlp/v1/metrics", "true", False),
            ("Development", "http://user:pass@prometheus:9090/api/v1/otlp/v1/metrics", "true", False),
            ("Production", "https://metrics.example.test/api/v1/otlp/v1/metrics", "false", True),
        ]
        for environment, endpoint, flag, accepted in cases:
            with self.subTest(environment=environment, endpoint=endpoint, flag=flag):
                app = MagicMock()
                app.state.settings.environment = environment
                with patch.dict(os.environ, {"BIZCONNECT_OBSERVABILITY_ENABLED": "true",
                        "BIZCONNECT_METRICS_ENDPOINT": endpoint, "BIZCONNECT_METRICS_ALLOW_DEVELOPMENT_HTTP": flag}), \
                        patch.object(observability, "MeterProvider"), \
                        patch.object(observability, "PeriodicExportingMetricReader"), \
                        patch.object(observability, "OTLPMetricExporter"):
                    if accepted:
                        observability.configure(app)
                        app.add_middleware.assert_called_once()
                    else:
                        with self.assertRaises(ValueError):
                            observability.configure(app)
                        app.add_middleware.assert_not_called()


if __name__ == "__main__":
    unittest.main()
