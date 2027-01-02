"""Select service images from changed Docker build inputs; never builds or publishes."""
import argparse
import fnmatch
import json
import os
from pathlib import Path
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


CI_INPUTS = [".github/workflows/build-images.yml", ".github/workflows/service-ci.yml"]


def row(service):
    name = SERVICES[service]
    return {"service": service, "solution": f"{directory(service)}/BizConnect.{name}.sln" if name else ""}


def select(paths, *, root=ROOT):
    """Services whose Docker build inputs (or the shared CI definition) changed."""
    paths = [path for path in paths if not path.endswith(".md")]  # Documentation never changes an image.
    selected = []
    for service in SERVICES:
        # The whole service directory (tests included, as the old per-service workflows did),
        # every other file its Dockerfile copies, and the shared CI definition.
        inputs = [directory(service) + "/"] + build_inputs(service, root) + CI_INPUTS
        if any(matches(path, source) for path in paths for source in inputs):
            selected.append(row(service))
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
    parser.add_argument("--working-tree", action="store_true", help="preview changes against --base, including new files")
    args = parser.parse_args()
    services = args.services.replace(" ", "")
    if services in ("", "changed"):
        if args.working_tree:
            raw = git("diff", "--no-renames", "--name-only", "-z", args.base or "HEAD", "--")
            raw += git("ls-files", "--others", "--exclude-standard", "-z")
            paths = [p.decode("utf-8") for p in raw.split(b"\0") if p]
        else:
            paths = changed_paths(args.base, args.head)
        matrix = select(paths)
    else:
        requested = list(SERVICES) if services == "all" else [s for s in services.split(",") if s]
        if not requested or any(service not in SERVICES for service in requested):
            parser.error("Unknown service; use: changed, all, or " + ", ".join(SERVICES))
        matrix = {"include": [row(service) for service in dict.fromkeys(requested)]}
    encoded = json.dumps(matrix, separators=(",", ":"))
    print(encoded)
    if os.environ.get("GITHUB_OUTPUT"):
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            output.write(f"matrix={encoded}\nhas_images={str(bool(matrix['include'])).lower()}\n")


if __name__ == "__main__":
    main()
