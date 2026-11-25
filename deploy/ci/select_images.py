"""Select service images from changed Docker build inputs; never builds or publishes."""
import argparse
import fnmatch
import json
import os
from pathlib import Path
import re
import shlex
import subprocess

ROOT = Path(__file__).resolve().parents[2]
SERVICES = {
    "gateway": "Gateway",
    "iam": "IAM",
    "platform-tenant": "PlatformTenant",
    "company-membership": "CompanyMembership",
    "community-event": "CommunityEvent",
    "b2b-networking": "B2BNetworking",
    "billing-payment": "BillingPayment",
    "notification": "Notification",
    "insights-audit": "InsightsAudit",
    "ai": None,
}


def directory(service):
    return "gateway" if service == "gateway" else f"services/{service}-service"


def build_inputs(service, root=ROOT):
    context = "services/ai-service/" if service == "ai" else ""
    dockerfile = ("gateway/src/BizConnect.Gateway/Dockerfile" if service == "gateway"
                  else f"{directory(service)}/Dockerfile")
    inputs = [dockerfile, context + ".dockerignore"]
    for line in (root / dockerfile).read_text(encoding="utf-8").splitlines():
        if not line.upper().startswith("COPY "):
            continue
        instruction = line[5:].strip()
        if instruction.startswith("--from="):
            continue  # An earlier build stage, not a repository input.
        while instruction.startswith("--"):
            instruction = instruction.split(None, 1)[1]
        sources = json.loads(instruction) if instruction.startswith("[") else shlex.split(instruction)
        inputs.extend(context + source.removeprefix("./") for source in sources[:-1])
    return inputs


def matches(path, source):
    return (source in (".", "") or path.startswith(source.rstrip("/")+"/")
            or fnmatch.fnmatchcase(path, source))


def select(paths, *, automatic=False, root=ROOT):
    selected = []
    for service, name in SERVICES.items():
        workflow = f".github/workflows/{service}-ci.yml"
        inputs = build_inputs(service, root) + [workflow, ".github/workflows/service-ci.yml"]
        if not any(matches(path, source) for path in paths for source in inputs):
            continue
        if automatic:
            # Existing service workflows own their direct push builds. Leave them
            # out of this shared-input workflow, including pushes changing both.
            text = (root / workflow).read_text(encoding="utf-8")
            push_paths = re.findall(r'^\s+- ["\']([^"\']+)["\']\s*$', text, re.MULTILINE)
            if any(fnmatch.fnmatchcase(path, pattern) for path in paths for pattern in push_paths):
                continue
        selected.append({"service": service, "solution": (
            f"{directory(service)}/BizConnect.{name}.sln" if name else "")})
    return {"include": selected}


def git(*args):
    result = subprocess.run(["git", *args], cwd=ROOT, capture_output=True, check=False)
    if result.returncode:
        raise RuntimeError("Cannot read Git comparison; provide an available base_ref.")
    return result.stdout


def changed_paths(base, head):
    if base and set(base) == {"0"}:
        raw = git("ls-tree", "-r", "--name-only", "-z", head)
    else:
        raw = git("diff", "--no-renames", "--name-only", "-z", base or "HEAD^", head, "--")
    return [path.decode("utf-8") for path in raw.split(b"\0") if path]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", default="")
    parser.add_argument("--head", default="HEAD")
    parser.add_argument("--services", default="changed", help="changed, all, or comma-separated service names")
    parser.add_argument("--automatic", action="store_true", help="leave direct pushes to service CI")
    parser.add_argument("--working-tree", action="store_true", help="preview changes against --base, including new files")
    args = parser.parse_args()
    if args.services == "changed":
        if args.working_tree:
            raw = git("diff", "--no-renames", "--name-only", "-z", args.base or "HEAD", "--")
            raw += git("ls-files", "--others", "--exclude-standard", "-z")
            paths = [p.decode("utf-8") for p in raw.split(b"\0") if p]
        else:
            paths = changed_paths(args.base, args.head)
        matrix = select(paths, automatic=args.automatic)
    else:
        requested = list(SERVICES) if args.services == "all" else args.services.split(",")
        if any(service.strip() not in SERVICES for service in requested):
            parser.error("Unknown service; use: " + ", ".join(SERVICES))
        matrix = {"include": [{"service": service, "solution": (
            f"{directory(service)}/BizConnect.{SERVICES[service]}.sln" if SERVICES[service] else "")}
            for service in dict.fromkeys(s.strip() for s in requested)]}
    encoded = json.dumps(matrix, separators=(",", ":"))
    print(encoded)
    if os.environ.get("GITHUB_OUTPUT"):
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            output.write(f"matrix={encoded}\nhas_images={str(bool(matrix['include'])).lower()}\n")


if __name__ == "__main__":
    main()
