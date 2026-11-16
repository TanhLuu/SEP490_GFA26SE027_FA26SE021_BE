"""Direct database access used only where an outside system would act (e-mail code, PayOS result) or for password hashes."""
import asyncio
import json
import subprocess
import uuid
from datetime import datetime, timezone

import asyncpg

import config

HASH_FILE = config.STATE_DIR / "hashes.txt"


async def connect(db):
    c = await asyncpg.connect(database=db, **config.PG)
    await c.set_type_codec("jsonb", encoder=json.dumps, decoder=json.loads, schema="pg_catalog")
    return c


def run(coro):
    return asyncio.run(coro)


def now():
    return datetime.now(timezone.utc)


def hashes():
    """Test@12345 hashed by the real IAM hasher (tools/hasher); generated once and reused."""
    if not HASH_FILE.exists():
        exe = config.STATE_DIR / "bin" / "hasher" / "Hasher.exe"
        out = subprocess.run([str(exe)], input=f"{config.PASSWORD}\n300\n", capture_output=True, text=True, check=True).stdout
        HASH_FILE.write_text(out, encoding="utf-8")
    return HASH_FILE.read_text(encoding="utf-8").split()


def hash_for(key):
    h = hashes()
    return h[sum(map(ord, key)) % len(h)]


async def _q(dbname, sql, *args, fetch="val"):
    c = await connect(dbname)
    try:
        return await getattr(c, "fetch" + fetch if fetch != "exec" else "execute")(sql, *args)
    finally:
        await c.close()


def val(dbname, sql, *args):
    return run(_q(dbname, sql, *args))


def rows(dbname, sql, *args):
    return run(_q(dbname, sql, *args, fetch=""))


def account_id(email):
    return val("iam_db", "select account_id from account where lower(email)=lower($1)", email)


def company_of(email):
    return val("iam_db", """select ara.target_scope_id from account a join account_role_assignment ara using(account_id)
        join role r using(role_id) where lower(a.email)=lower($1) and r.code='BUSINESS_OWNER' and ara.status='ACTIVE'""", email)


async def activate_account(email):
    """What VerifyEmailCommandHandler does after a correct code: ACTIVE + verified + token consumed + AccountEmailVerified."""
    c = await connect("iam_db")
    try:
        async with c.transaction():
            row = await c.fetchrow("select account_id, status from account where lower(email)=lower($1) for update", email)
            if row is None:
                raise RuntimeError("no account " + email)
            if row["status"] != "PENDING_VERIFICATION":
                return row["account_id"]
            t = now()
            await c.execute("update account set status='ACTIVE', email_verified_at=$2, status_changed_at=$2, updated_at=$2, version=version+1 where account_id=$1",
                            row["account_id"], t)
            await c.execute("update account_action_token set consumed_at=$2 where account_id=$1 and purpose='EMAIL_VERIFICATION' and consumed_at is null and invalidated_at is null",
                            row["account_id"], t)
            eid = uuid.uuid4()
            await c.execute("insert into outbox_message(event_id,event_type,aggregate_type,aggregate_id,payload_version,payload,occurred_at) values($1,'AccountEmailVerified','Account',$2,1,$3,$4)",
                            eid, row["account_id"], {"eventId": str(eid), "accountId": str(row["account_id"]), "occurredAt": t.isoformat(),
                                                    "_integration": {"causationId": None, "correlationId": "seed-" + eid.hex}, "eventVersion": 1}, t)
            return row["account_id"]
    finally:
        await c.close()


async def set_password(email, hash_):
    """Precomputed IAM hash; no forced change (replaces the e-mailed temporary password of AA and staff)."""
    c = await connect("iam_db")
    try:
        async with c.transaction():
            aid = await c.fetchval("select account_id from account where lower(email)=lower($1)", email)
            if aid is None:
                raise RuntimeError("no account " + email)
            t = now()
            await c.execute("update password_credential set password_hash=$2, algorithm='ASPNETCORE_IDENTITY_PBKDF2_V3', password_changed_at=$3, must_change_password=false, credential_version=credential_version+1 where account_id=$1",
                            aid, hash_, t)
            await c.execute("update account_action_token set invalidated_at=$2 where account_id=$1 and purpose='INITIAL_PASSWORD_SETUP' and consumed_at is null and invalidated_at is null", aid, t)
            await c.execute("update account_security_state set failed_login_count=0, locked_until=null, updated_at=$2 where account_id=$1", aid, t)
            return aid
    finally:
        await c.close()
