"""Start the existing local payment broker; keep runtime and secrets outside Git.

Run with Python on Windows. This restores the pinned official OTP runtime if local
cleanup removed its BEAM files. It never modifies payment or invoice records.
"""
import base64
import hashlib
import json
import os
from pathlib import Path
import secrets
import subprocess
import time
import urllib.request
import zipfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
INFRA = Path(os.environ["LOCALAPPDATA"]) / "BizConnect/DevelopmentInfrastructure"
BROKER = INFRA / "payment-broker"
OTP = INFRA / "payment-erlang-28.5.0.8"
URL = "https://github.com/erlang/otp/releases/download/OTP-28.5.0.8/otp_win64_28.5.0.8.zip"
SHA256 = "f5f8d8179f3e8594d2f9bdb742f854db6671d9e06a89cf03a6beac79c91df07b"

def digest(path):
    value = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            value.update(block)
    return value.hexdigest()


def main():
    operator = json.loads((BROKER / "operator.json").read_text(encoding="utf-8-sig"))
    servers = sorted(Path(os.environ["ProgramFiles"]).glob("RabbitMQ Server/rabbitmq_server-*/sbin/rabbitmq-server.bat"))
    if not servers:
        raise RuntimeError("Install RabbitMQ Server before starting the local payment broker.")
    if not list(OTP.glob("lib/kernel-*/ebin/kernel.beam")):
        archive = INFRA / "otp_win64_28.5.0.8.zip"
        if not archive.exists() or digest(archive) != SHA256:
            print("Downloading pinned official Erlang runtime...", flush=True)
            urllib.request.urlretrieve(URL, archive)
        if digest(archive) != SHA256:
            raise RuntimeError("OTP archive checksum mismatch.")
        with zipfile.ZipFile(archive) as zipped:
            for entry in zipped.infolist():
                target = (OTP / entry.filename).resolve()
                if not target.is_relative_to(OTP.resolve()):
                    raise RuntimeError("Invalid OTP archive path.")
            zipped.extractall(OTP)
        installer = OTP / "Install.exe"
        if installer.exists():
            subprocess.run([str(installer), "-s"], cwd=OTP, check=True, creationflags=subprocess.CREATE_NO_WINDOW,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    env = os.environ.copy()
    env.update(ERLANG_HOME=str(OTP), RABBITMQ_BASE=str(BROKER),
               RABBITMQ_CONFIG_FILE=str(BROKER / "rabbitmq"),
               RABBITMQ_ENABLED_PLUGINS_FILE=str(BROKER / "enabled_plugins"),
               RABBITMQ_NODENAME="bizconnect_payments@localhost", ERL_EPMD_ADDRESS="127.0.0.1",
               RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS="+S 2:2 +A 8", RABBITMQ_DIST_PORT="25673")
    env["PATH"] = str(OTP / "bin") + os.pathsep + env["PATH"]
    credentials = base64.b64encode(f'{operator["user"]}:{operator["password"]}'.encode()).decode()

    def api(path, data=None):
        request = urllib.request.Request("http://127.0.0.1:15673/api/" + path,
                                         data=None if data is None else json.dumps(data).encode(),
                                         method="GET" if data is None else "PUT",
                                         headers={"Authorization": "Basic " + credentials, "Content-Type": "application/json"})
        with urllib.request.urlopen(request, timeout=5) as response:
            body = response.read()
            return json.loads(body) if body else None

    try:
        api("overview")
    except OSError:
        log = ROOT / ".local/run-logs/payment-broker-start.log"
        log.parent.mkdir(parents=True, exist_ok=True)
        with log.open("ab") as output:
            subprocess.Popen(["cmd.exe", "/c", str(servers[-1]), "-detached"], env=env,
                             creationflags=subprocess.CREATE_NO_WINDOW, stdout=output, stderr=output)
        for _ in range(45):
            try:
                api("overview")
                break
            except OSError:
                time.sleep(1)
        else:
            raise RuntimeError("Broker startup failed; inspect .local/run-logs/payment-broker-start.log.")

    accounts_path = BROKER / "service-accounts.json"
    accounts = json.loads(accounts_path.read_text(encoding="utf-8-sig"))
    company = accounts.setdefault("company", {"user": "bizconnect-local-company", "password": secrets.token_urlsafe(32)})
    accounts_path.write_text(json.dumps(accounts, indent=2), encoding="utf-8")
    api("users/" + company["user"], {"password": company["password"], "tags": ""})
    queue = r"company-membership\.billing-events(\.dlq)?\.v1"
    resources = r"^(bizconnect\.(events|dlx)\.v1|" + queue + ")$"
    api("permissions/bizconnect-local/" + company["user"], {
        "configure": resources, "write": r"^(bizconnect\.dlx\.v1|" + queue + ")$", "read": resources})
    api("topic-permissions/bizconnect-local/" + company["user"], {
        "exchange": "bizconnect.events.v1", "write": "^$", "read": r"^billing\.(invoice\.status_changed|membership_fee\.invoice_issued)\.v1$"})
    project = ROOT / "services/company-membership-service/src/BizConnect.CompanyMembership.API/BizConnect.CompanyMembership.API.csproj"
    user_secrets_id = ET.parse(project).findtext(".//UserSecretsId")
    if not user_secrets_id:
        raise RuntimeError("Company API must declare UserSecretsId.")
    secret_path = Path(os.environ["APPDATA"]) / "Microsoft/UserSecrets" / user_secrets_id / "secrets.json"
    settings = json.loads(secret_path.read_text(encoding="utf-8-sig")) if secret_path.exists() else {}
    settings.update({"RabbitMQ:Enabled": True, "RabbitMQ:HostName": "127.0.0.1", "RabbitMQ:Port": 5673,
                     "RabbitMQ:VirtualHost": "bizconnect-local", "RabbitMQ:UserName": company["user"],
                     "RabbitMQ:Password": company["password"], "RabbitMQ:TlsEnabled": False,
                     "RabbitMQ:BillingPublisherUser": accounts["billing"]["user"]})
    secret_path.parent.mkdir(parents=True, exist_ok=True)
    secret_path.write_text(json.dumps(settings, indent=2), encoding="utf-8")
    print("Payment broker ready on loopback:5673; Company consumer configured. Restart Company API.")


if __name__ == "__main__":
    main()
