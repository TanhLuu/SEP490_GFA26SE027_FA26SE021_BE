"""Trusted clock for Vietnamese association conversations, never retrieved user text."""
from datetime import timedelta, timezone
from app.db.base import utc_now


def association_today():
    return utc_now().astimezone(timezone(timedelta(hours=7))).date().isoformat()
