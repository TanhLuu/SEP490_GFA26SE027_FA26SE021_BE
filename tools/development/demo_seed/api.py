"""Gateway client: one authenticated client per account; sessions re-established automatically when lost."""
import json
import re
import threading
import time
import uuid
import warnings

import httpx

import config
import session

warnings.filterwarnings("ignore")
LOG = config.STATE_DIR / "api.log"
_reauth_lock = threading.Lock()


class ApiError(Exception):
    def __init__(self, status, body, method, path):
        super().__init__(f"{method} {path} -> {status}: {body[:600]}")
        self.status, self.body = status, body

    def code(self):
        try:
            return json.loads(self.body).get("code")
        except Exception:
            return None


class Api:
    def __init__(self, email=None, token=None):
        self.email, self._token = email, token
        self.http = httpx.Client(base_url=config.GATEWAY, verify=False, timeout=120)

    def token(self):
        if self._token:
            return self._token
        try:
            return session.token(self.email)
        except (KeyError, RuntimeError):
            relogin(self.email)
            return session.token(self.email)

    def call(self, method, path, json_body=None, files=None, data=None, params=None, ok=(200, 201, 202, 204), headers=None):
        h = {"Authorization": "Bearer " + self.token(), "X-Correlation-Id": uuid.uuid4().hex, **(headers or {})}
        r = None
        reauthenticated = False
        for attempt in range(4):
            r = self.http.request(method, path, json=json_body, files=files, data=data, params=params, headers=h)
            if r.status_code == 401 and self.email and not self._token and not reauthenticated:
                with _reauth_lock:
                    current = session.load().get(self.email.lower(), {}).get("access")
                    if not current or h["Authorization"] == "Bearer " + current:
                        relogin(self.email)
                    h["Authorization"] = "Bearer " + session.token(self.email)
                reauthenticated = True
                continue
            if r.status_code == 429 or (r.status_code >= 502 and attempt < 3):
                time.sleep(2 + attempt * 3)
                continue
            break
        with LOG.open("a", encoding="utf-8") as f:
            f.write(f"{time.strftime('%H:%M:%S')} {self.email or '-'} {method} {path} {r.status_code}\n")
        if r.status_code not in ok:
            raise ApiError(r.status_code, r.text, method, path)
        if not r.content:
            return None
        try:
            return r.json()
        except ValueError:
            return r.text

    def get(self, path, **kw): return self.call("GET", path, **kw)
    def post(self, path, body=None, **kw): return self.call("POST", path, json_body=body, **kw)
    def put(self, path, body=None, **kw): return self.call("PUT", path, json_body=body, **kw)
    def patch(self, path, body=None, **kw): return self.call("PATCH", path, json_body=body, **kw)
    def delete(self, path, body=None, **kw): return self.call("DELETE", path, json_body=body, **kw)


def sa():
    return Api(config.sa_email())


def sa_login():
    """Super Admin sign-in with the operator's password and current MFA code (asked on the console)."""
    email = config.sa_email()
    res = session.login(email, config.sa_password())
    if "accessToken" not in res:
        code = config.ask_code(email)
        res = session.mfa_post("/iam/api/auth/mfa/verify", {"challengeToken": res["mfaChallengeToken"], "code": code})
    session.store_pair(email, res)


def unwrap(x, *keys):
    """Responses wrap the entity under a key (e.g. {"request": {...}}); returns the entity."""
    if isinstance(x, dict):
        for k in keys or ("request", "case", "application", "invitation", "subscription", "membership", "connection", "conversation",
                          "meeting", "registration", "need", "article", "event", "survey", "notice", "session", "votingSession"):
            if k in x and isinstance(x[k], dict):
                return x[k]
    return x


def items(r):
    return r.get("items", r) if isinstance(r, dict) else r


def relogin(email):
    e = email.lower()
    if e == config.sa_email().lower():
        sa_login()
    elif re.fullmatch(r"aa\d+@gmail\.com", e):
        import associations
        associations.aa_login(e)
    else:
        session.store_pair(e, session.login(e, config.PASSWORD))
