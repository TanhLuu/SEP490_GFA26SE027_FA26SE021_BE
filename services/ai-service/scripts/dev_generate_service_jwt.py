"""LOCAL DEVELOPMENT ONLY. Not an IAM issuer and never production tooling.

Reuses a private test key between token generations. Only public.pem belongs
in the AI runtime container. Artifacts stay in the ignored service .local tree.
"""
import argparse
import os
from pathlib import Path
import re
from time import time
from uuid import uuid4

import jwt
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa


def main() -> None:
    parser = argparse.ArgumentParser(description="NOT A REAL IAM TOKEN: local development RS256 signing tool")
    parser.add_argument("--issuer", default="https://localhost:5100")
    parser.add_argument("--audience", default="bizconnect.local")
    parser.add_argument("--kid", default="ollama-dev-key")
    parser.add_argument("--subject", default="ollama-api-test-client")
    parser.add_argument("--lifetime", type=int, default=300)
    parser.add_argument("--output-dir", default=str(Path(__file__).resolve().parents[1] / ".local" / "iam"))
    args = parser.parse_args()
    if os.environ.get("AI_ENVIRONMENT", "Development") != "Development":
        parser.error("This tool is only for local Development")
    if not 1 <= args.lifetime <= 300 or re.fullmatch(r"[A-Za-z0-9._:-]{1,100}", args.subject) is None:
        parser.error("Invalid lifetime or symbolic service subject")
    if not args.issuer.strip() or not args.audience.strip() or re.fullmatch(r"[A-Za-z0-9._:-]{1,128}", args.kid) is None:
        parser.error("Invalid issuer, audience or kid")
    local_root = (Path(__file__).resolve().parents[1] / ".local").resolve()
    output = Path(args.output_dir).resolve()
    if not output.is_relative_to(local_root):
        parser.error("Signing artifacts must stay inside the ignored service .local directory")
    output.mkdir(parents=True, exist_ok=True, mode=0o700)
    private_path, public_path, token_path = (output / name for name in ("private.pem", "public.pem", "service.jwt"))
    if any(path.is_symlink() for path in (private_path, public_path, token_path)):
        parser.error("Signing artifact symlinks are not allowed")
    try:
        if private_path.exists():
            key = serialization.load_pem_private_key(private_path.read_bytes(), password=None)
            if not isinstance(key, rsa.RSAPrivateKey) or key.key_size < 2048:
                raise ValueError
        else:
            key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
            with private_path.open("xb") as destination:
                os.chmod(private_path, 0o600)
                destination.write(key.private_bytes(serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8, serialization.NoEncryption()))
        public = key.public_key().public_bytes(serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo)
        if public_path.exists() and public_path.read_bytes() != public:
            parser.error("Public/private test keys disagree; do not rotate runtime trust silently")
        public_path.write_bytes(public)
        now = int(time())
        claims = {"iss": args.issuer, "aud": args.audience, "sub": args.subject, "service": args.subject,
                  "iat": now, "nbf": now, "exp": now + args.lifetime, "jti": str(uuid4())}
        token = jwt.encode(claims, key, algorithm="RS256", headers={"kid": args.kid, "typ": "JWT"})
        token_path.write_text(token, encoding="ascii")
        os.chmod(token_path, 0o600)
    except (ValueError, OSError):
        parser.error("Cannot safely create/read local test signing artifacts")
    print("Development token written; NOT A REAL IAM TOKEN. Lifetime: " + str(args.lifetime) + " seconds.")
    print("Artifacts: " + str(output) + "; mount only public.pem into AI runtime.")


if __name__ == "__main__":
    main()
