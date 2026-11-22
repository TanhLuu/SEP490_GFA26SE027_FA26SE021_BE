"""RFC 6238 TOTP (SHA1, 6 digits, 30 s) for the administrator factors this job enrolls; secrets stay in the local scratch store."""
import base64
import hashlib
import hmac
import json
import os
import struct
import time
from pathlib import Path

import config
SECRETS = config.RUNTIME / "totp.json"


def code(secret_b32, at=None, digits=6, period=30):
    key = base64.b32decode(secret_b32.replace(" ", "").upper() + "=" * (-len(secret_b32.replace(" ", "")) % 8))
    counter = int((at or time.time()) // period)
    h = hmac.new(key, struct.pack(">Q", counter), hashlib.sha1).digest()
    o = h[-1] & 0x0F
    return str((struct.unpack(">I", h[o:o + 4])[0] & 0x7FFFFFFF) % 10 ** digits).zfill(digits)


USED = config.RUNTIME / "totp-used.json"


def fresh_code(secret):
    """A code from a 30 s window not used before for this secret (IAM rejects replays), not about to expire."""
    used = json.loads(USED.read_text(encoding="utf-8")) if USED.exists() else {}
    key = hashlib.sha256(secret.encode()).hexdigest()[:16]
    while True:
        step = int(time.time() // 30)
        if 30 - time.time() % 30 < 4 or used.get(key, -1) >= step:
            time.sleep(30 - time.time() % 30 + 0.5)
            continue
        used[key] = step
        USED.write_text(json.dumps(used), encoding="utf-8")
        return code(secret)


def remember(email, secret, factor_id):
    d = json.loads(SECRETS.read_text(encoding="utf-8")) if SECRETS.exists() else {}
    d[email.lower()] = {"secret": secret, "factorId": str(factor_id)}
    SECRETS.write_text(json.dumps(d), encoding="utf-8")


def secret(email):
    d = json.loads(SECRETS.read_text(encoding="utf-8")) if SECRETS.exists() else {}
    return d.get(email.lower(), {}).get("secret")
