"""Chạy bộ Report 5 đại diện và xuất dữ liệu điền ba mẫu, không sửa test gốc."""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import csv
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

from catalog import CASES

BE = Path(__file__).resolve().parents[2]
REPOS = {"be": BE, "web": BE.parent / "SEP490_GFA26SE027_FA26SE021_FE_WEB",
         "mobile": BE.parent / "SEP490_GFA26SE027_FA26SE021_FE_MOBILE"}
VN = timezone(timedelta(hours=7))
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
LABELS = {"Passed": "Đạt", "Failed": "Không đạt", "Pending": "Chưa chạy"}


def source_path(item):
    root = REPOS[item["repo"]].resolve()
    path = (root / item["source"]).resolve()
    if not path.is_relative_to(root):
        raise ValueError("Đường dẫn test vượt ra ngoài repo.")
    return path


def method_name(item):
    text = source_path(item).read_text(encoding="utf-8-sig")
    namespace = re.search(r"namespace\s+([\w.]+)", text)
    if not namespace:
        raise ValueError("Không xác định được namespace test.")
    return f"{namespace[1]}.{source_path(item).stem}.{item['selector']}"


def validate(cases):
    ids, selectors = set(), set()
    required = {"id", "module", "level", "kind", "condition", "procedure", "expected", "target", "title", "report", "repo", "runner", "source", "selector"}
    for item in cases:
        if not required <= item.keys() or item["id"] in ids:
            raise ValueError("Ca thiếu trường hoặc trùng mã.")
        ids.add(item["id"])
        if item["runner"] not in {"dotnet", "pytest", "vitest", "flutter", "manual"} or item["repo"] not in REPOS:
            raise ValueError("Runner hoặc repo không hợp lệ.")
        if not all(item[k].strip() for k in ["title", "condition", "procedure", "expected", "target"]):
            raise ValueError("Ca thiếu điều kiện, thao tác hoặc kết quả.")
        if item["kind"] not in {"N", "A", "B"}:
            raise ValueError("Loại ca phải là N/A/B.")
        if item["runner"] == "manual":
            continue
        path = source_path(item)
        text = path.read_text(encoding="utf-8-sig")
        key = (item["repo"], item["source"], item["selector"])
        if not item["selector"] or key in selectors or item["selector"] not in text:
            raise ValueError(f"{item['id']}: selector không tồn tại hoặc bị chọn trùng.")
        selectors.add(key)
        if item["runner"] == "dotnet":
            # Chỉ dùng Fact, tránh một Theory sinh nhiều ca mà thống kê thành một.
            pattern = r"\[Fact(?P<options>[^\]]*)\]\s*public\s+(?:async\s+)?(?:void|Task)\s+" + re.escape(item["selector"]) + r"\("
            fact = re.search(pattern, text)
            if not fact or "Skip" in fact["options"]:
                raise ValueError(f"{item['id']}: cần Fact không Skip, chạy đúng một ca.")
            method_name(item)


def title_pattern(items):
    # Match kết thúc tên, giữ được tiền tố describe/group; escape toàn bộ ký tự regex.
    return "(?:^| )(?:" + "|".join(re.escape(c["selector"]) for c in items) + ")$"


def match_outcomes(items, observations, exit_code):
    result = {}
    for item in items:
        observed = [status for code, status in observations if code == item["id"]]
        if len(observed) != 1:
            result[item["id"]] = ("Failed", "Thiếu hoặc trùng kết quả; không thể xác nhận ca đã chạy.")
        elif observed[0] != "Passed":
            result[item["id"]] = ("Failed", "Ca lỗi hoặc bị bỏ qua; xem log riêng.")
        elif exit_code:
            result[item["id"]] = ("Failed", "Runner kết thúc lỗi; không xác nhận đạt từ kết quả một phần.")
        else:
            result[item["id"]] = ("Passed", "")
    return result


def parse_trx(path, items):
    root = ET.parse(path).getroot()
    definitions = {}
    for definition in root.findall(".//t:UnitTest", NS):
        method = definition.find("t:TestMethod", NS)
        if method is not None:
            definitions[definition.get("id")] = method.get("className", "").split(",")[0] + "." + method.get("name", "")
    observations = []
    by_name = {method_name(c): c["id"] for c in items}
    for row in root.findall(".//t:UnitTestResult", NS):
        name = definitions.get(row.get("testId"), row.get("testName", ""))
        if name in by_name:
            observations.append((by_name[name], row.get("outcome")))
        else:
            raise ValueError("Runner thực thi ca ngoài danh sách đã chọn.")
    return observations


def parse_pytest(path, items):
    root = ET.parse(path).getroot()
    observations = []
    for row in root.iter("testcase"):
        matches = [c for c in items if c["selector"] == row.get("name") and Path(c["source"]).stem == row.get("classname", "").split(".")[-1]]
        if len(matches) != 1:
            raise ValueError("Không đối chiếu được kết quả pytest.")
        outcome = "Failed" if any(row.find(tag) is not None for tag in ("failure", "error", "skipped")) else "Passed"
        observations.append((matches[0]["id"], outcome))
    return observations


def parse_vitest(path, items):
    document = json.loads(path.read_text(encoding="utf-8-sig"))
    observations = []
    for file in document.get("testResults", []):
        for row in file.get("assertionResults", []):
            matches = [c for c in items if Path(file["name"]).resolve() == source_path(c) and row.get("title") == c["selector"]]
            if not matches:
                if row.get("status") not in {"pending", "skipped", "todo", "disabled"}:
                    raise ValueError("Vitest thực thi ca ngoài danh sách đã chọn.")
                continue
            status = "Passed" if row.get("status") == "passed" else "Failed"
            observations.append((matches[0]["id"], status))
    return observations


def parse_flutter(path, items):
    tests, suites, observations = {}, {}, []
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        try:
            event = json.loads(line)
        except ValueError:
            continue  # flutter emits tool diagnostics before its machine protocol.
        if not isinstance(event, dict):
            continue
        if event.get("type") == "suite":
            suites[event["suite"]["id"]] = event["suite"]["path"]
        if event.get("type") == "testStart":
            test = event["test"]
            tests[test["id"]] = test
        if event.get("type") == "testDone":
            test = tests.get(event["testID"], {})
            matches = [c for c in items if test.get("name", "").endswith(c["selector"]) and
                       Path(suites.get(test.get("suiteID"), "")).resolve() == source_path(c)]
            suite_path = suites.get(test.get("suiteID"), "")
            is_loader = (test.get("name", "").replace("\\", "/") == "loading " + suite_path.replace("\\", "/")
                         and not test.get("groupIDs") and test.get("line") is None)
            if not matches and test and not test.get("hidden", False) and not is_loader:
                raise ValueError("Flutter thực thi ca ngoài danh sách đã chọn.")
            for item in matches:
                observations.append((item["id"], "Passed" if event.get("result") == "success" and not event.get("skipped") else "Failed"))
    return observations


def find_flutter():
    executable = shutil.which("flutter")
    if executable:
        return executable
    properties = REPOS["mobile"] / "android/local.properties"
    if properties.exists():
        match = re.search(r"^flutter\.sdk=(.+)$", properties.read_text(encoding="utf-8-sig"), re.M)
        if match:
            sdk = match[1].strip().replace("\\\\", "\\").replace("\\:", ":")
            executable = Path(sdk) / "bin" / ("flutter.bat" if os.name == "nt" else "flutter")
            if executable.is_file():
                return str(executable)
    raise FileNotFoundError("Chưa tìm thấy Flutter SDK.")


def command_for(runner, items, directory):
    if runner == "dotnet":
        project = next(source_path(items[0]).parent.glob("*.csproj"))
        names = "|".join("FullyQualifiedName=" + method_name(c) for c in items)
        return ["dotnet", "test", str(project), "--configuration", "Release", "--filter", names,
                "--logger", "trx;LogFileName=results.trx", "--results-directory", str(directory), "--verbosity", "quiet", "--nologo"], BE, directory / "results.trx", parse_trx
    if runner == "pytest":
        root = BE / "services/ai-service"
        python = root / (".venv/Scripts/python.exe" if os.name == "nt" else ".venv/bin/python")
        nodes = [str(source_path(c).relative_to(root)) + "::" + c["selector"] for c in items]
        return [str(python), "-m", "pytest", *nodes, "-q", "--junitxml=" + str(directory / "results.xml")], root, directory / "results.xml", parse_pytest
    files = sorted(set(c["source"] for c in items))
    if runner == "vitest":
        executable = "npx.cmd" if os.name == "nt" else "npx"
        return [executable, "--no-install", "vitest", "run", *files, "--maxWorkers=1", "--testNamePattern", title_pattern(items),
                "--reporter=json", "--outputFile", str(directory / "results.json")], REPOS["web"], directory / "results.json", parse_vitest
    return [find_flutter(), "test", *files, "--concurrency=1", "--name", title_pattern(items), "--machine"], REPOS["mobile"], directory / "runner.private.log", parse_flutter


def execute(items, output):
    groups = defaultdict(list)
    for item in items:
        if item["runner"] == "manual":
            continue
        project = str(source_path(item).parent) if item["runner"] == "dotnet" else ""
        groups[(item["runner"], project)].append(item)
    results = {}
    for index, ((runner, _), group) in enumerate(groups.items(), 1):
        directory = output / f"{index:02d}-{runner}"
        directory.mkdir()
        print(f"Đang chạy {runner}: {', '.join(c['id'] for c in group)}", flush=True)
        try:
            command, cwd, evidence, parser = command_for(runner, group, directory)
            env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", PYTHONIOENCODING="utf-8")
            with (directory / "runner.private.log").open("w", encoding="utf-8") as log:
                process = subprocess.run(command, cwd=cwd, env=env, stdout=log, stderr=subprocess.STDOUT,
                                         encoding="utf-8", timeout=600, check=False)
            observations = parser(evidence, group) if evidence.is_file() else []
            outcomes = match_outcomes(group, observations, process.returncode)
        except (OSError, ValueError, ET.ParseError, subprocess.TimeoutExpired, StopIteration):
            # Không in lỗi thô vì có thể chứa dữ liệu fixture hoặc cấu hình môi trường.
            outcomes = {c["id"]: ("Failed", "Không thu được bằng chứng hợp lệ; xem log riêng của runner.") for c in group}
        for code, (status, note) in outcomes.items():
            results[code] = dict(status=status, note=note, evidence=str(directory.relative_to(output)))
        print(f"Kết quả nhóm: {sum(v[0] == 'Passed' for v in outcomes.values())}/{len(group)} đạt.", flush=True)
    return results


def export(output, cases, results, suite):
    now = datetime.now(VN).isoformat(timespec="seconds")
    rows = []
    for item in cases:
        result = results.get(item["id"], dict(status="Pending", note="Cần thực hiện trên môi trường thật." if item["runner"] == "manual" else "Không thuộc lượt chạy này.", evidence=""))
        rows.append(dict(item, **result, executed_at=now if item["id"] in results else ""))
    totals = Counter(r["status"] for r in rows)
    summary = dict(suite=suite, executed_at=now, total=len(rows), passed=totals["Passed"], failed=totals["Failed"], pending=totals["Pending"],
                   automated=sum(c["runner"] != "manual" for c in cases), manual=sum(c["runner"] == "manual" for c in cases))
    (output / "results.json").write_text(json.dumps(dict(summary=summary, cases=rows), ensure_ascii=False, indent=2), encoding="utf-8")
    # CSV là đầu ra của runner để sao chép vào mẫu, không ghi đè workbook người dùng.
    columns = ["Mã ca", "Nhóm", "Cấp kiểm thử", "Hàm/đối tượng", "Tên ca", "N/A/B", "Tiền điều kiện và dữ liệu", "Thao tác", "Kết quả mong đợi", "Kết quả chạy", "Thời điểm", "Nguồn test", "Selector", "Bằng chứng", "Ghi chú"]
    functions = {}
    for item in cases:
        if item["level"] == "Unit":
            primary = item["target"].split(" / ")[0]
            functions.setdefault(primary, f"UF{len(functions) + 1:02d}")
    with (output / "Functions.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["Mã hàm và tên sheet", "Lớp hoặc module", "Hàm chính", "Mã ca", "Số ca"])
        for primary, code in functions.items():
            cls, _, function = primary.rpartition(".")
            ids = [c["id"] for c in cases if c["level"] == "Unit" and c["target"].split(" / ")[0] == primary]
            writer.writerow([code, cls, function or primary, ", ".join(ids), len(ids)])
    for unit, name in [(True, "Unit-Test.csv"), (False, "Test-Report.csv")]:
        with (output / name).open("w", encoding="utf-8-sig", newline="") as stream:
            writer = csv.writer(stream)
            writer.writerow(columns + ["Mã hàm và tên sheet"])
            for row in rows:
                if (row["level"] == "Unit") != unit:
                    continue
                writer.writerow([row["id"], row["module"], row["level"], row["target"], row["title"], row["kind"], row["condition"], row["procedure"], row["expected"], LABELS[row["status"]], row["executed_at"], row["repo"] + "/" + row["source"] if row["source"] else "Thao tác thật", row["selector"], row["evidence"], row["note"], functions.get(row["target"].split(" / ")[0], "") if unit else ""])
    lines = ["# Kết quả bộ test đại diện Report 5", "", f"Thời điểm: {now}", "",
        f"Tổng {len(rows)} ca: **{summary['passed']} đạt, {summary['failed']} không đạt, {summary['pending']} chưa chạy**.", "",
        "| Mã | Nhóm | Ca kiểm thử | Kết quả |", "|---|---|---|---|"]
    lines.extend(f"| {r['id']} | {r['module']} | {r['title']} | {LABELS[r['status']]} |" for r in rows)
    (output / "ket-qua.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    (output / "Test-Documentation.md").write_text("\n".join([
        "# Nội dung dùng cho Report 5 Test Documentation", "",
        "## 1. Phạm vi", "Bộ ca đại diện: Unit và Integration/System trong hai CSV. Đây là phạm vi báo cáo đã tuyển chọn, không phải toàn bộ bộ hồi quy hay cam kết đã bao phủ mọi yêu cầu Report 2.",
        "Cần đối chiếu mã yêu cầu chính thức của đồ án trước khi nộp; mã nhóm nghiệp vụ trong catalog không thay cho mã yêu cầu đó.", "",
        "## 2. Chiến lược", "Dùng phân lớp tương đương, giá trị biên, chuyển trạng thái và kiểm tra quyền. Unit: hàm/quy tắc và mock có kiểm soát. Component: Vitest/Flutter với API giả. API B2B: WebApplicationFactory, SQLite bộ nhớ và IAM kiểm soát. Các ca này không chứng minh RLS trên PostgreSQL, model AI thật hay PayOS thật.",
        "System/phi chức năng được ghi riêng ST-01 đến ST-08 và phải có bằng chứng môi trường thật trước khi ghi đạt. Dữ liệu mẫu AI không chứng minh độ chính xác vận hành.", "",
        "## 3. Kế hoạch và môi trường", "Công cụ: dotnet test/xUnit, pytest, Vitest/Testing Library, flutter test. Điền phiên bản máy, phần mềm, người thực hiện và lịch chạy thực tế của nhóm. Không điền tên người hoặc ngày thực hiện giả.",
        "Môi trường tự động không cần DB/container mới; API test dùng SQLite bộ nhớ. Không thay cấu hình hoặc dữ liệu ứng dụng đang chạy. Ca hệ thống chỉ dùng dữ liệu/môi trường test đã được cho phép.", "",
        "## 4. Test cases", "Unit-Test.csv dùng cho Report5_Unit Test.xls; Test-Report.csv dùng cho Report5_Test Report.xlsx. Một ca nguồn được chọn đúng một lần. Các giá trị cùng quy tắc trong một Fact là bộ dữ liệu của ca, không cộng thành nhiều ca để tăng số lượng.", "",
        "## 5. Kết quả", f"Lượt này: {summary['passed']} đạt; {summary['failed']} không đạt; {summary['pending']} chưa chạy; tổng {len(rows)} ca.",
        "Thống kê thực hiện/đạt chỉ áp dụng bộ đại diện; không gọi đó là code coverage. Chỉ ghi các vòng thực sự chạy. Bộ hồi quy đầy đủ vẫn giữ riêng, không nhập nhầm tổng test của nó vào thống kê bộ đại diện.",
        "Mẫu gốc cần sửa #REF!, công thức vòng 2/3 tham chiếu nhầm cột F, và công thức đếm có thể tính cả dòng nhóm. Không giữ số liệu ví dụ của mẫu. Mật độ 100 ca/KLOC là giá trị mẫu, cần đối chiếu quy định môn học thay vì xem là yêu cầu mặc định.", "",
    ]), encoding="utf-8")
    return summary


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--suite", choices=["unit", "other", "all"], default="all")
    parser.add_argument("--list", action="store_true", help="Chỉ kiểm tra và xem danh sách, không chạy test.")
    parser.add_argument("--output", type=Path, help="Thư mục mới cho kết quả; không ghi đè lượt cũ.")
    args = parser.parse_args(argv)
    validate(CASES)
    items = [c for c in CASES if args.suite == "all" or (c["level"] == "Unit") == (args.suite == "unit")]
    if args.list:
        for item in items:
            print(f"{item['id']} | {item['module']} | {item['title']} | {item['level']}")
        print(f"Tổng {len(items)} ca; {sum(c['runner'] == 'manual' for c in items)} ca thao tác thật.")
        return 0
    output = args.output.resolve() if args.output else Path(tempfile.mkdtemp(prefix="report5-", dir=ensure_artifacts()))
    if args.output:
        output.mkdir(parents=True, exist_ok=False)
    results = execute(items, output)
    summary = export(output, CASES, results, args.suite)
    latest = ensure_artifacts() / "LATEST.md"
    latest.write_text("\n".join([
        "# Kết quả Report 5 gần nhất", "",
        f"Nhóm chạy: {args.suite}. {summary['passed']} đạt; {summary['failed']} không đạt; {summary['pending']} chưa chạy.", "",
        f"- [Bảng kết quả]({(output / 'ket-qua.md').as_posix()})",
        f"- [Dữ liệu Unit Test.xls]({(output / 'Unit-Test.csv').as_posix()})",
        f"- [Dữ liệu Test Report.xlsx]({(output / 'Test-Report.csv').as_posix()})",
        f"- [Nội dung Test Documentation.docx]({(output / 'Test-Documentation.md').as_posix()})", "",
    ]), encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False))
    print(f"Kết quả và dữ liệu ba mẫu: {output}")
    return 1 if summary["failed"] else 0


def ensure_artifacts():
    path = BE / ".artifacts/report5"
    path.mkdir(parents=True, exist_ok=True)
    return path


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        raise SystemExit(main())
    except (OSError, ValueError):
        raise SystemExit("Không thể chạy bộ Report 5: kiểm tra catalog, đường dẫn hoặc thư mục kết quả. Không in cấu hình bí mật.") from None
