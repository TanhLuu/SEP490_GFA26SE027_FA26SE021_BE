"""Settings of the demo seed, read from environment variables. Secrets are never written to disk by the seed.

Required at run time (asked interactively when missing):
  SEED_SA_EMAIL, SEED_SA_PASSWORD        Super Admin account of the target machine (its MFA code is asked when needed)
Optional:
  SEED_GATEWAY            default https://localhost:5000
  SEED_PG_HOST/PORT/USER/PASSWORD        default 127.0.0.1 / 5432 / postgres / 12345 (direct writes: e-mail verification,
                          passwords, payment results)
  SEED_PAYOS_CLIENT_ID, SEED_PAYOS_API_KEY, SEED_PAYOS_CHECKSUM_KEY,
  SEED_BANK_BIN, SEED_BANK_NAME, SEED_ACCOUNT_NUMBER, SEED_ACCOUNT_HOLDER
                          PayOS receiving account used by the platform and by every association (skipped when missing)
  SEED_SMTP_HOST (smtp.gmail.com), SEED_SMTP_PORT (587), SEED_SMTP_USERNAME, SEED_SMTP_PASSWORD,
  SEED_SMTP_FROM_EMAIL, SEED_SMTP_FROM_NAME (BizConnect)
                          SMTP configured and activated at the end (left as found when missing)
  SEED_OLLAMA_URL         default http://localhost:11434/v1 ; SEED_CHAT_MODEL qwen2.5:3b ; SEED_EMBED_MODEL qwen3-embedding:0.6b
"""
import getpass
import os
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
STATE_DIR = HERE / ".seed_state"
STATE_DIR.mkdir(exist_ok=True)
RUNTIME = Path(os.environ.get("LOCALAPPDATA", str(Path.home()))) / "Temp" / "bizconnect-seed"
RUNTIME.mkdir(parents=True, exist_ok=True)

GATEWAY = os.environ.get("SEED_GATEWAY", "https://localhost:5000")
PG = dict(host=os.environ.get("SEED_PG_HOST", "127.0.0.1"), port=int(os.environ.get("SEED_PG_PORT", "5432")),
          user=os.environ.get("SEED_PG_USER", "postgres"), password=os.environ.get("SEED_PG_PASSWORD", "12345"))
PASSWORD = "Test@12345"

_cache = {}


def sa_email():
    if "sa" not in _cache:
        _cache["sa"] = os.environ.get("SEED_SA_EMAIL") or input("Email Super Admin: ").strip()
    return _cache["sa"]


def sa_password():
    if "sap" not in _cache:
        _cache["sap"] = os.environ.get("SEED_SA_PASSWORD") or getpass.getpass("Mật khẩu Super Admin: ")
    return _cache["sap"]


def ask_code(email, why="đăng nhập"):
    return input(f"Mã MFA hiện tại của {email} ({why}): ").strip()


SECRETS_FILE = HERE / "secrets.local.json"  # local only (gitignored): PayOS test account used when SEED_PAYOS_* are not set


def _local_secrets():
    try:
        import json
        return json.loads(SECRETS_FILE.read_text(encoding="utf-8"))
    except Exception:
        return {}


def payos():
    keys = ["SEED_PAYOS_CLIENT_ID", "SEED_PAYOS_API_KEY", "SEED_PAYOS_CHECKSUM_KEY", "SEED_BANK_BIN", "SEED_BANK_NAME",
            "SEED_ACCOUNT_NUMBER", "SEED_ACCOUNT_HOLDER"]
    local = _local_secrets()
    vals = {k: os.environ.get(k) or local.get(k) for k in keys}
    if not all(vals.values()):
        return None
    return {"merchantId": vals["SEED_PAYOS_CLIENT_ID"], "apiKey": vals["SEED_PAYOS_API_KEY"], "checksumKey": vals["SEED_PAYOS_CHECKSUM_KEY"],
            "bankBin": vals["SEED_BANK_BIN"], "bankName": vals["SEED_BANK_NAME"], "accountNumber": vals["SEED_ACCOUNT_NUMBER"],
            "accountHolder": vals["SEED_ACCOUNT_HOLDER"]}


def smtp():
    if not (os.environ.get("SEED_SMTP_USERNAME") and os.environ.get("SEED_SMTP_PASSWORD")):
        return None
    user = os.environ["SEED_SMTP_USERNAME"]
    return {"smtpHost": os.environ.get("SEED_SMTP_HOST", "smtp.gmail.com"), "smtpPort": int(os.environ.get("SEED_SMTP_PORT", "587")),
            "securityMode": "STARTTLS", "authType": "APP_PASSWORD", "username": user, "credential": os.environ["SEED_SMTP_PASSWORD"],
            "fromEmail": os.environ.get("SEED_SMTP_FROM_EMAIL", user), "fromDisplayName": os.environ.get("SEED_SMTP_FROM_NAME", "BizConnect"),
            "replyToEmail": None}


OLLAMA_URL = os.environ.get("SEED_OLLAMA_URL", "http://localhost:11434/v1")
CHAT_MODEL = os.environ.get("SEED_CHAT_MODEL", "qwen2.5:3b")
EMBED_MODEL = os.environ.get("SEED_EMBED_MODEL", "qwen3-embedding:0.6b")
