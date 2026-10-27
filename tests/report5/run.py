"""Chạy 66 ca Report 5 và xuất dữ liệu điền ba mẫu, không sửa test gốc."""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import csv
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

from catalog import CASES

BE = Path(__file__).resolve().parents[2]
VN = timezone(timedelta(hours=7))
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
LABELS = {"Passed": "Đạt", "Failed": "Không đạt", "Pending": "Chưa chạy"}
TEST_ATTRIBUTE = r"\[\w*(?:Fact|Theory)\w*(?P<options>\([^\]]*\))?\]"


def source_path(test):
    root = BE.resolve()
    path = (root / test["source"]).resolve()
    if not path.is_relative_to(root):
        raise ValueError("Đường dẫn test vượt ra ngoài repo.")
    return path


def method_name(test):
    """Tên đầy đủ xUnit dùng trong --filter: namespace, lớp chứa method và tên method."""
    text = source_path(test).read_text(encoding="utf-8-sig")
    namespace = re.search(r"namespace\s+([\w.]+)", text)
    found = re.search(TEST_ATTRIBUTE + r"(?:\s*(?:\[[^\]]+\]|//[^\n]*))*\s*public\s+(?:async\s+)?(?:void|[\w.]*Task)\s+"
                      + re.escape(test["selector"]) + r"\(", text)
    if not namespace or not found:
        raise ValueError(f"Không tìm thấy test {test['selector']}.")
    if found["options"] and "Skip" in found["options"]:
        raise ValueError(f"Test {test['selector']} đang bị Skip.")
    return f"{namespace[1]}.{enclosing_class(text, found.start())}.{test['selector']}"


LITERALS = re.compile(r'@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])+\'|//[^\n]*|/\*.*?\*/', re.S)


def enclosing_class(text, position):
    """Lớp trong cùng có thân chứa vị trí method; bỏ chuỗi và comment trước khi đếm ngoặc."""
    code = LITERALS.sub(lambda m: " " * len(m.group()), text)
    best = None
    for declared in re.finditer(r"\bclass\s+(\w+)", code[:position]):
        start = code.find("{", declared.end())
        depth, index = 0, start
        while index < len(code):
            depth += {"{": 1, "}": -1}.get(code[index], 0)
            if depth == 0:
                break
            index += 1
        if start < position < index and (best is None or start > best[0]):
            best = (start, declared.group(1))
    if best is None:
        raise ValueError("Không xác định được lớp chứa test.")
    return best[1]


def dotnet_project(test):
    for directory in source_path(test).parents:
        if not directory.is_relative_to(BE):
            break
        projects = list(directory.glob("*.csproj"))
        if len(projects) == 1:
            return projects[0]
        if projects:
            raise ValueError("Không xác định duy nhất project test.")
    raise ValueError("Không tìm thấy project test trong repo BE.")


def validate(cases):
    ids = set()
    for item in cases:
        if item["id"] in ids:
            raise ValueError(f"Trùng mã {item['id']}.")
        ids.add(item["id"])
        if not all(item[k].strip() for k in ["title", "condition", "steps", "expected", "owner"]):
            raise ValueError(f"{item['id']}: thiếu điều kiện, thao tác, kết quả hoặc người sở hữu.")
        if not item["tests"] and not item["note"]:
            raise ValueError(f"{item['id']}: cần test tự động hoặc ghi chú thực hiện tay.")
        for test in item["tests"]:
            method_name(test)


def parse_trx(path):
    """Kết quả theo tên đầy đủ; một Theory sinh nhiều dòng và mọi dòng phải đạt."""
    root = ET.parse(path).getroot()
    definitions = {}
    for definition in root.findall(".//t:UnitTest", NS):
        method = definition.find("t:TestMethod", NS)
        if method is not None:
            definitions[definition.get("id")] = method.get("className", "").split(",")[0] + "." + method.get("name", "")
    outcomes = defaultdict(list)
    for row in root.findall(".//t:UnitTestResult", NS):
        outcomes[definitions.get(row.get("testId"), "")].append(row.get("outcome"))
    return outcomes


def run_project(project, names, directory):
    directory.mkdir()
    command = ["dotnet", "test", str(project), "--configuration", "Release",
               "--filter", "|".join("FullyQualifiedName=" + n for n in sorted(names)),
               "--logger", "trx;LogFileName=results.trx", "--results-directory", str(directory),
               "--verbosity", "quiet", "--nologo"]
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1")
    with (directory / "runner.private.log").open("w", encoding="utf-8") as log:
        process = subprocess.run(command, cwd=BE, env=env, stdout=log, stderr=subprocess.STDOUT,
                                 encoding="utf-8", timeout=1200, check=False)
    evidence = directory / "results.trx"
    return (parse_trx(evidence) if evidence.is_file() else {}), process.returncode


def execute(items, output):
    """Chạy mỗi test một lần dù nhiều ca dùng chung, rồi suy kết quả từng ca."""
    by_project = defaultdict(set)
    for item in items:
        for test in item["tests"]:
            by_project[dotnet_project(test)].add(method_name(test))
    observed = {}
    for index, (project, names) in enumerate(sorted(by_project.items()), 1):
        directory = output / f"{index:02d}-{project.stem}"
        print(f"Đang chạy {project.stem}: {len(names)} test", flush=True)
        try:
            outcomes, code = run_project(project, names, directory)
        except (OSError, ET.ParseError, subprocess.TimeoutExpired):
            outcomes, code = {}, 1
        for name in names:
            rows = outcomes.get(name, [])
            ok = bool(rows) and all(r == "Passed" for r in rows) and code == 0
            observed[name] = ("Passed" if ok else "Failed", str(directory.relative_to(output)))
        print(f"Kết quả: {sum(observed[n][0] == 'Passed' for n in names)}/{len(names)} test đạt.", flush=True)
    results = {}
    for item in items:
        tests = [observed[method_name(t)] for t in item["tests"]]
        passed = sum(s == "Passed" for s, _ in tests)
        evidence = ", ".join(sorted({e for _, e in tests}))
        if item["note"]:
            auto = f"Test tự động hỗ trợ: {passed}/{len(tests)} đạt. " if tests else ""
            results[item["id"]] = dict(status="Pending", note=auto + item["note"], evidence=evidence)
        else:
            results[item["id"]] = dict(status="Passed" if passed == len(tests) else "Failed",
                                       note="" if passed == len(tests) else f"{len(tests) - passed}/{len(tests)} test không đạt; xem log riêng.",
                                       evidence=evidence)
    return results


def export(output, cases, results):
    now = datetime.now(VN).isoformat(timespec="seconds")
    rows = []
    for item in cases:
        result = results.get(item["id"], dict(status="Pending", note=item["note"] or "Không thuộc lượt chạy này.", evidence=""))
        rows.append(dict(item, **result, executed_at=now if item["id"] in results else ""))
    totals = Counter(r["status"] for r in rows)
    summary = dict(executed_at=now, total=len(rows), passed=totals["Passed"], failed=totals["Failed"], pending=totals["Pending"],
                   automated=sum(not c["note"] for c in cases), manual=sum(bool(c["note"]) for c in cases))
    (output / "results.json").write_text(json.dumps(dict(summary=summary, cases=rows), ensure_ascii=False, indent=2), encoding="utf-8")
    # CSV là đầu ra để sao chép vào mẫu, không ghi đè workbook của người dùng.
    with (output / "Test-Cases.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["Mã Test", "Tên Test Case", "Feature / Workflow", "Tiền điều kiện & Dữ liệu test", "Các bước thực hiện",
                         "Kết quả mong đợi", "Trạng thái thực thi", "Người sở hữu", "Kết quả chạy", "Thời điểm", "Ghi chú"])
        for row in rows:
            automation = "; ".join(f"{Path(t['source']).stem}.{t['selector']}" for t in row["tests"]) or "Manual"
            if row["note"] and row["tests"]:
                automation = "Manual; hỗ trợ: " + automation
            writer.writerow([row["id"], row["title"], row["feature"], row["condition"], row["steps"], row["expected"],
                             automation, row["owner"], LABELS[row["status"]], row["executed_at"], row["note"]])
    lines = ["# Kết quả 66 ca Report 5", "", f"Thời điểm: {now}", "",
             f"Tổng {len(rows)} ca: **{summary['passed']} đạt, {summary['failed']} không đạt, {summary['pending']} chưa chạy / làm tay**.", "",
             "| Mã | Nhóm | Ca kiểm thử | Người sở hữu | Kết quả |", "|---|---|---|---|---|"]
    lines.extend(f"| {r['id']} | {r['group']} | {r['title']} | {r['owner']} | {LABELS[r['status']]} |" for r in rows)
    (output / "ket-qua.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    return summary


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--group", choices=["Tính năng", "E2E", "Chuyển trạng thái", "Phi chức năng", "all"], default="all")
    parser.add_argument("--list", action="store_true", help="Chỉ kiểm tra và xem danh sách, không chạy test.")
    parser.add_argument("--output", type=Path, help="Thư mục mới cho kết quả; không ghi đè lượt cũ.")
    args = parser.parse_args(argv)
    validate(CASES)
    items = [c for c in CASES if args.group in ("all", c["group"])]
    if args.list:
        for item in items:
            print(f"{item['id']} | {item['group']} | {item['title']} | {item['owner']} | {len(item['tests'])} test")
        print(f"Tổng {len(items)} ca; {sum(bool(c['note']) for c in items)} ca làm tay hoặc đo riêng.")
        return 0
    output = args.output.resolve() if args.output else Path(tempfile.mkdtemp(prefix="report5-", dir=ensure_artifacts()))
    if args.output:
        output.mkdir(parents=True, exist_ok=False)
    summary = export(output, CASES, execute(items, output))
    (ensure_artifacts() / "LATEST.md").write_text("\n".join([
        "# Kết quả Report 5 gần nhất", "",
        f"Nhóm chạy: {args.group}. {summary['passed']} đạt; {summary['failed']} không đạt; {summary['pending']} chưa chạy hoặc làm tay.", "",
        f"- [Bảng kết quả]({(output / 'ket-qua.md').as_posix()})",
        f"- [Dữ liệu 8 cột cho Report 5]({(output / 'Test-Cases.csv').as_posix()})", "",
    ]), encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False))
    print(f"Kết quả: {output}")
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
    except (OSError, ValueError) as error:
        raise SystemExit(f"Không thể chạy bộ Report 5: {error}") from None
