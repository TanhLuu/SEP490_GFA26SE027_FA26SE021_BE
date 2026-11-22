"""Check Firebase settings or prepare the ignored files mounted by compose.fcm.yml."""
import argparse
import json
import os
from pathlib import Path
import re
import sys


def validate(raw, project):
    if not re.fullmatch(r"[a-z][a-z0-9-]{4,28}[a-z0-9]", project):
        raise ValueError("FCM_PROJECT_ID must be a Firebase project ID")
    try:
        account = json.loads(raw)
    except (TypeError, ValueError):
        raise ValueError("FIREBASE_SERVICE_ACCOUNT_JSON must contain valid JSON") from None
    if not isinstance(account, dict) or account.get("type") != "service_account":
        raise ValueError("Firebase credentials must be a service account JSON")
    if account.get("project_id") != project:
        raise ValueError("Firebase service account and FCM_PROJECT_ID must match")
    email = account.get("client_email")
    if not isinstance(email, str) or not email.endswith(".iam.gserviceaccount.com"):
        raise ValueError("Firebase service account client_email is missing or invalid")
    key = account.get("private_key")
    if not isinstance(key, str) or "-----BEGIN PRIVATE KEY-----" not in key or "-----END PRIVATE KEY-----" not in key:
        raise ValueError("Firebase service account private_key is missing or invalid")


def prepare(directory, raw, project):
    validate(raw, project)
    directory = Path(directory)
    directory.mkdir(mode=0o700, parents=True, exist_ok=True)
    for name, content in (
        ("firebase-admin.json", raw),
        ("fcm.env", f"FCM_PROJECT_ID={project}\n"),
    ):
        path = directory / name
        path.write_text(content, encoding="utf-8", newline="\n")
        path.chmod(0o600)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", nargs="?", help="Directory for the runtime credential and fcm.env")
    parser.add_argument("--credentials-file", type=Path, help="Read the Firebase Admin JSON from a local file")
    parser.add_argument("--project-id", default=os.environ.get("FCM_PROJECT_ID", ""))
    parser.add_argument("--check-only", action="store_true", help="Validate without writing credentials to disk")
    args = parser.parse_args()
    if not args.check_only and not args.directory:
        parser.error("directory is required unless --check-only is used")
    raw = args.credentials_file.read_text(encoding="utf-8-sig") if args.credentials_file else os.environ.get("FIREBASE_SERVICE_ACCOUNT_JSON", "")
    validate(raw, args.project_id)
    if not args.check_only:
        prepare(args.directory, raw, args.project_id)
    print("Firebase settings checked: service-account JSON and project ID match. Credential contents were not logged.")


if __name__ == "__main__":
    try:
        main()
    except ValueError as error:
        sys.exit(str(error))
    except OSError:
        sys.exit("Could not read or write the Firebase credential files")
