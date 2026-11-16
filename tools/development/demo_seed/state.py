"""Progress of the seed (ids of created things), kept in .seed_state/state.json so every step can be re-run safely."""
import json
import threading

import config
from session import _Lock

FILE = config.STATE_DIR / "state.json"
_lock = threading.RLock()


def load():
    try:
        return json.loads(FILE.read_text(encoding="utf-8"))
    except Exception:
        return {}


def get(key, default=None):
    return load().get(key, default)


def put(key, value):
    with _Lock():
        s = load()
        s[key] = value
        tmp = FILE.with_suffix(".tmp")
        tmp.write_text(json.dumps(s, ensure_ascii=False, indent=1), encoding="utf-8")
        tmp.replace(FILE)


def update(key, **fields):
    with _Lock():
        s = load()
        rec = s.get(key, {})
        rec.update(fields)
        s[key] = rec
        tmp = FILE.with_suffix(".tmp")
        tmp.write_text(json.dumps(s, ensure_ascii=False, indent=1), encoding="utf-8")
        tmp.replace(FILE)
        return rec


def add_done(group, key):
    with _Lock():
        s = load()
        done = set(s.get(group, []))
        done.add(key)
        s[group] = sorted(done)
        tmp = FILE.with_suffix(".tmp")
        tmp.write_text(json.dumps(s, ensure_ascii=False, indent=1), encoding="utf-8")
        tmp.replace(FILE)


def is_done(group, key):
    return key in set(load().get(group, []))
