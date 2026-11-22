"""BizConnect demo seed (30 associations, 105 businesses, 150 staff, content and cases) through the running services' APIs.

  python seed_demo.py check                 preflight only
  python seed_demo.py all                   every step (resumable: done items are skipped on re-run)
  python seed_demo.py <step> [<step> ...]   catalog businesses associations memberships content b2b extras finalize renewal_history

Read README.md first (environment variables, prerequisites)."""
import subprocess
import sys
import time

import config

STEPS = ["catalog", "businesses", "associations", "memberships", "content", "b2b", "extras", "finalize", "renewal_history"]


def tools():
    for name, proj in (("hasher", "Hasher.csproj"), ("rewrap", "Rewrap.csproj")):
        exe = config.STATE_DIR / "bin" / name / (proj.replace(".csproj", ".exe"))
        if not exe.exists():
            print(f"  build {name} ...")
            subprocess.run(["dotnet", "build", "-c", "Release", "-o", str(config.STATE_DIR / "bin" / name)], cwd=config.HERE / "tools" / name,
                           check=True, capture_output=True)


def check():
    import httpx
    import api
    import db
    r = httpx.get(config.GATEWAY + "/iam/health", verify=False, timeout=10)
    print("  gateway:", r.status_code)
    print("  database:", db.val("iam_db", "select count(*) from account"), "tài khoản trong iam_db")
    tools()
    db.hashes()
    api.sa_login()
    print("  đăng nhập SA: ok")
    print("  PayOS:", "có" if config.payos() else "không có (bỏ qua tài khoản nhận tiền)")
    print("  SMTP:", "có" if config.smtp() else "không có (giữ nguyên)")


def main(args):
    steps = STEPS if args == ["all"] else args
    if not steps or steps == ["check"]:
        check()
        return
    unknown = [s for s in steps if s not in STEPS]
    if unknown:
        sys.exit(f"bước không hợp lệ: {unknown}; các bước: {STEPS}")
    check()
    for s in steps:
        t = time.time()
        print(f"== {s}", flush=True)
        __import__(s).run()
        print(f"== {s} xong ({(time.time() - t) / 60:.1f} phút)", flush=True)


if __name__ == "__main__":
    main(sys.argv[1:])
