"""Progress of the seed (ids of created things), kept in .seed_state/state.json so every step can be re-run safely."""
import json
import threading
import time

import config
from session import _Lock

FILE = config.STATE_DIR / "state.json"
_lock = threading.RLock()


def load():
    for attempt in range(20):
        try:
            return json.loads(FILE.read_text(encoding="utf-8"))
        except FileNotFoundError:
            return {}
        except PermissionError:
            if attempt == 19:
                raise
            time.sleep(0.05)


def _replace(tmp):
    # Windows readers can briefly hold a handle that prevents an atomic rename.
    for attempt in range(20):
        try:
            tmp.replace(FILE)
            return
        except PermissionError:
            if attempt == 19:
                raise
            time.sleep(0.05)


def get(key, default=None):
    return load().get(key, default)


def put(key, value):
    with _Lock():
        s = load()
        s[key] = value
        tmp = FILE.with_suffix(".tmp")
        tmp.write_text(json.dumps(s, ensure_ascii=False, indent=1), encoding="utf-8")
        _replace(tmp)


def update(key, **fields):
    with _Lock():
        s = load()
        rec = s.get(key, {})
        rec.update(fields)
        s[key] = rec
        tmp = FILE.with_suffix(".tmp")
        tmp.write_text(json.dumps(s, ensure_ascii=False, indent=1), encoding="utf-8")
        _replace(tmp)
        return rec


def add_done(group, key):
    with _Lock():
        s = load()
        done = set(s.get(group, []))
        done.add(key)
        s[group] = sorted(done)
        tmp = FILE.with_suffix(".tmp")
        tmp.write_text(json.dumps(s, ensure_ascii=False, indent=1), encoding="utf-8")
        _replace(tmp)


def is_done(group, key):
    return key in set(load().get(group, []))
