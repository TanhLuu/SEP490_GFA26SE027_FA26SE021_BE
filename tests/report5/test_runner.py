"""Kiểm tra runner không báo đạt nhầm, không phải ca nghiệp vụ Report 5."""
import csv
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import run


class ReportRunnerTests(unittest.TestCase):
    def test_catalog_has_unique_real_selectors_and_correct_report_split(self):
        run.validate(run.CASES)
        self.assertEqual(20, sum(c["level"] == "Unit" for c in run.CASES))
        self.assertEqual(8, sum(c["level"] != "Unit" and c["runner"] != "manual" for c in run.CASES))
        self.assertEqual(8, sum(c["runner"] == "manual" for c in run.CASES))
        self.assertTrue(all(c["repo"] == "be" for c in run.CASES))
        nested = next(c for c in run.CASES if c["id"] == "IT-01")
        self.assertEqual("BizConnect.IAM.IntegrationTests.csproj", run.dotnet_project(nested).name)

    def test_duplicate_ids_and_source_selection_are_rejected(self):
        first = run.CASES[0]
        with self.assertRaises(ValueError):
            run.validate([first, first])
        with self.assertRaises(ValueError):
            run.validate([first, dict(first, id="UT-999")])

    def test_missing_selector_and_theory_are_rejected(self):
        with self.assertRaises(ValueError):
            run.validate([dict(run.CASES[0], selector="NoSuchBusinessCase")])
        item = next(c for c in run.CASES if c["id"] == "UT-05")
        with self.assertRaises(ValueError):
            run.validate([dict(item, selector="CalendarTermsHandleMonthEnds")])

    def test_source_cannot_escape_repo(self):
        with self.assertRaises(ValueError):
            run.source_path(dict(run.CASES[0], source="../other-private-repo/test.py"))

    def test_missing_skipped_duplicate_or_failed_process_never_passes(self):
        item = run.CASES[0]
        for observations, exit_code in [([], 0), ([(item["id"], "NotExecuted")], 0),
                ([(item["id"], "Passed"), (item["id"], "Passed")], 0), ([(item["id"], "Passed")], 1)]:
            with self.subTest(observations=observations, exit_code=exit_code):
                self.assertEqual("Failed", run.match_outcomes([item], observations, exit_code)[item["id"]][0])

    def test_trx_maps_definition_and_does_not_accept_an_unselected_case(self):
        item = run.CASES[0]
        name = run.method_name(item)
        cls, method = name.rsplit(".", 1)
        text = f'<TestRun xmlns="{run.NS["t"]}"><TestDefinitions><UnitTest id="1"><TestMethod className="{cls}" name="{method}"/></UnitTest></TestDefinitions><Results><UnitTestResult testId="1" outcome="Passed"/></Results></TestRun>'
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "result.trx"
            path.write_text(text, encoding="utf-8")
            self.assertEqual([(item["id"], "Passed")], run.parse_trx(path, [item]))
            path.write_text(text.replace(method, "DifferentCase"), encoding="utf-8")
            with self.assertRaises(ValueError):
                run.parse_trx(path, [item])

    def test_pytest_skipped_case_is_not_a_success(self):
        item = next(c for c in run.CASES if c["runner"] == "pytest")
        text = f'<testsuites><testsuite><testcase name="{item["selector"]}" classname="{Path(item["source"]).stem}"><skipped/></testcase></testsuite></testsuites>'
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "results.xml"
            path.write_text(text, encoding="utf-8")
            self.assertEqual([(item["id"], "Failed")], run.parse_pytest(path, [item]))

    def test_frontend_sources_and_runners_are_rejected(self):
        for repo, runner in [("web", "vitest"), ("mobile", "flutter"), ("be", "vitest")]:
            with self.subTest(repo=repo, runner=runner), self.assertRaises(ValueError):
                run.validate([dict(run.CASES[0], repo=repo, runner=runner)])

    def test_exports_keep_manual_and_unexecuted_cases_pending(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory)
            summary = run.export(path, run.CASES, {"UT-01": dict(status="Passed", note="", evidence="proof")}, "unit")
            self.assertEqual((1, 0, 35), (summary["passed"], summary["failed"], summary["pending"]))
            with (path / "Unit-Test.csv").open(encoding="utf-8-sig", newline="") as stream:
                self.assertEqual(20, len(list(csv.DictReader(stream))))
            with (path / "Test-Report.csv").open(encoding="utf-8-sig", newline="") as stream:
                rows = list(csv.DictReader(stream))
                self.assertEqual(16, len(rows))
                self.assertTrue(all(r["Kết quả chạy"] == "Chưa chạy" for r in rows))
            with (path / "Functions.csv").open(encoding="utf-8-sig", newline="") as stream:
                functions = list(csv.DictReader(stream))
                self.assertEqual(20, sum(int(r["Số ca"]) for r in functions))
                self.assertTrue(all(len(r["Mã hàm và tên sheet"]) <= 31 for r in functions))

    def test_existing_output_directory_is_not_reused(self):
        with tempfile.TemporaryDirectory() as directory, patch.object(run, "execute") as execute:
            with self.assertRaises(FileExistsError):
                run.main(["--output", directory])
            execute.assert_not_called()


if __name__ == "__main__":
    unittest.main()
