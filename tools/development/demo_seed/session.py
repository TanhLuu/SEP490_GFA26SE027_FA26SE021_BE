"""Signed-in sessions of the seed. Tokens stay in a runtime folder outside the repo and are removed by `finalize`.
IAM limits per IP: login 10/min, refresh 30/min, MFA 5/min; calls are paced below those limits (shared by threads and processes)."""
import base64
import json
import os
import threading
import time

import httpx

import config

STORE = config.RUNTIME / "sessions.json"
PACE = config.RUNTIME / "pace.json"
LOCK_DIR = config.RUNTIME / "sessions.lock"
LIMITS = {"login": (8, 60), "refresh": (25, 60), "mfa": (4, 60)}
_thread_lock = threading.RLock()
_refresh_lock = threading.Lock()


class _Lock:
    def __enter__(self):
        _thread_lock.acquire()
        for _ in range(600):
            try:
                os.mkdir(LOCK_DIR)
                return self
            except FileExistsError:
                try:
                    if time.time() - LOCK_DIR.stat().st_mtime > 30:
                        os.rmdir(LOCK_DIR)
                except FileNotFoundError:
                    pass
                time.sleep(0.05)
        _thread_lock.release()
        raise RuntimeError("session store lock timeout")

    def __exit__(self, *a):
        try:
            os.rmdir(LOCK_DIR)
        finally:
            _thread_lock.release()


def _read(p, default):
    for attempt in range(20):
        try:
            return json.loads(p.read_text(encoding="utf-8"))
        except (FileNotFoundError, json.JSONDecodeError):
            return default
        except PermissionError:
            if attempt == 19:
                raise
            time.sleep(0.05)


def _write(p, data):
    tmp = p.with_suffix(f".{os.getpid()}.{threading.get_ident()}.tmp")
    tmp.write_text(json.dumps(data), encoding="utf-8")
    for attempt in range(20):
        try:
            os.replace(tmp, p)
            return
        except PermissionError:
            if attempt == 19:
                raise
            time.sleep(0.05)


def load():
    return _read(STORE, {})


def pace(kind):
    limit, window = LIMITS[kind]
    while True:
        with _Lock():
            p = _read(PACE, {})
            stamps = [t for t in p.get(kind, []) if time.time() - t < window]
            if len(stamps) < limit:
                stamps.append(time.time())
                p[kind] = stamps
                _write(PACE, p)
                return
            wait = window - (time.time() - stamps[0]) + 0.5
        time.sleep(max(0.5, wait))


def client():
    return httpx.Client(base_url=config.GATEWAY, verify=False, timeout=60)


def _post(kind, path, body, headers=None):
    r = None
    for attempt in range(8):
        pace(kind)
        r = client().post(path, json=body, headers=headers or {})
        if r.status_code != 429:
            return r
        time.sleep(15 + attempt * 10)
    return r


def login(email, password):
    r = _post("login", "/iam/api/auth/login", {"email": email, "password": password})
    if r.status_code != 200:
        raise RuntimeError(f"login {email}: {r.status_code} {r.text[:300]}")
    return r.json()


def mfa_post(path, body):
    r = _post("mfa", path, body)
    if r.status_code != 200:
        raise RuntimeError(f"{path}: {r.status_code} {r.text[:300]}")
    return r.json()


def store_pair(email, pair):
    with _Lock():
        data = load()
        data[email.lower()] = {"access": pair["accessToken"], "refresh": pair["refreshToken"], "t": time.time()}
        _write(STORE, data)


def refresh(email):
    s = load()[email.lower()]
    r = _post("refresh", "/iam/api/auth/refresh", {"refreshToken": s["refresh"]})
    if r.status_code != 200:
        raise RuntimeError(f"refresh {email}: {r.status_code} {r.text[:200]}")
    store_pair(email, r.json())


def token(email):
    # Read the actual expiry: machines can configure a shorter access-token lifetime.
    # Serialize refreshes so worker threads never rotate the same refresh token twice.
    with _refresh_lock:
        s = load().get(email.lower())
        if s is None:
            raise KeyError("no session for " + email)
        payload = s["access"].split(".")[1]
        expires = json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))["exp"]
        if time.time() >= expires - 30:
            refresh(email)
            s = load()[email.lower()]
        return s["access"]


def forget_all():
    for p in (STORE, PACE):
        p.unlink(missing_ok=True)
