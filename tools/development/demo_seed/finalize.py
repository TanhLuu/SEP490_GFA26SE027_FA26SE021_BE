"""Step 8 - remove the TOTP factors the seed enrolled for aa1..aa30 (the user sets MFA up later), configure and activate SMTP
from SEED_SMTP_*, export the account sheet, delete the runtime tokens and TOTP secrets."""
import shutil

import api
import config
import db
import report


async def _drop_factors():
    c = await db.connect("iam_db")
    try:
        async with c.transaction():
            ids = [r["account_id"] for r in await c.fetch(r"select account_id from account where email ~ '^aa([1-9]|[12][0-9]|30)@gmail\.com$'")]
            await c.execute("delete from mfa_recovery_code where factor_id in (select factor_id from mfa_factor where account_id = any($1::uuid[]))", ids)
            n = await c.execute("delete from mfa_factor where account_id = any($1::uuid[])", ids)
            await c.execute("update account_security_state set security_stamp=gen_random_uuid(), updated_at=now() where account_id = any($1::uuid[])", ids)
            return n
    finally:
        await c.close()


def smtp():
    s = config.smtp()
    if not s:
        print("  SMTP: không có SEED_SMTP_*, giữ nguyên cấu hình hiện có (đang tắt nếu seed đã tắt).")
        return
    a = api.sa()
    cur = a.get("/notification/api/admin/email-configuration")
    c = cur.get("configuration") if isinstance(cur, dict) else None
    saved = a.put("/notification/api/admin/email-configuration", {"notificationProviderId": c["notificationProviderId"] if c else None,
                                                                  "version": c["version"] if c else None, **s})
    if saved["status"] != "ACTIVE":
        a.post("/notification/api/admin/email-configuration/activate", {"version": saved["version"]})
    print("  SMTP: đã cấu hình và bật")


def run():
    print("  gỡ MFA tạm của AA:", db.run(_drop_factors()))
    smtp()
    report.write()
    shutil.rmtree(config.RUNTIME, ignore_errors=True)
    print("  đã xóa token và khóa TOTP tạm")
