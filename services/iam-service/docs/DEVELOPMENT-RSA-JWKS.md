# IAM RSA keys and Platform JWKS trust

## Local Development

Start IAM using its `https` launch profile, then Platform using its `https` launch
profile. Existing Development settings align issuer, audience and key ID:
`https://localhost:5100`, `bizconnect.local`, `iam-development-v1`.

If **both** `Jwt:PrivateKeyPath` and `Jwt:PublicKeyPath` are absent, IAM creates an
RSA-2048 pair once in the current user's local application-data directory:
`%LOCALAPPDATA%/BizConnect/IAM/DevelopmentKeys/` on Windows. Files are
`jwt-private.pem` and `jwt-public.pem`. Restart reuses the files. Windows directory
ACL permits the current user only; Unix directory/file modes are 0700/0600.
`Jwt:DevelopmentKeyDirectory` optionally selects an absolute private directory
outside the repository. Do not share or commit the private file.

Existing explicit PEM paths (including user-secrets) take precedence and must
remain valid and matching. A partially configured pair fails closed. Invalid
existing files or a missing private file with a surviving public file are never
silently regenerated. An interrupted first startup can recover the public half
from the existing private file without rotating the signing key.

IAM serves `GET /.well-known/jwks.json` anonymously: only `kty`, `use`, `alg`,
`kid`, `n`, `e` are returned. No private key, token, account or permission data.
Platform Development sets `Jwt:UseJwks=true` and obtains this metadata directly
from `Jwt:IamBaseUrl`; manual `Jwt:PublicKeyPem` copying is unnecessary.
No Gateway or other downstream-service trust configuration is changed.

HTTPS validation stays enabled. If local HTTPS is untrusted, run
`dotnet dev-certs https --trust` once on that developer machine. The database,
MFA encryption and machine-to-machine credentials retain their existing setup
requirements; this bootstrap configures only end-user JWT signing/public trust.

## Trust and failure behavior

Platform permits only its configured IAM HTTPS root authority, derived JWKS path
and configured `Jwt:KeyId`. Token-supplied `jku`/`x5u` are ignored. Redirects,
private/symmetric/weak keys, duplicate matching IDs and oversized responses are
rejected. Metadata is cached in memory and automatically refreshed after five
minutes; requested refresh is throttled to 30 seconds. An existing cached public
key can remain usable during a metadata outage. With no valid cached metadata,
authentication fails closed. Metadata caching never caches IAM sessions or RBAC:
every valid JWT still invokes live IAM account/session/scoped permission checks.
RS256, issuer, audience, lifetime and token-claim checks remain enforced.

Deleting the developer key directory changes the signing key on the next IAM
start and invalidates old tokens. Restart Platform after deliberate local key
replacement to discard cached metadata; do not replace keys on every startup.

## Production

No automatic RSA generation outside Development. Provision a dedicated private
key and matching public PEM through the existing `Jwt:PrivateKeyPath` and
`Jwt:PublicKeyPath` deployment configuration. Protect and persist the private
key outside Git; replicas must use the intended shared signing identity.

Platform defaults to `Jwt:UseJwks=false`, requiring explicit `Jwt:PublicKeyPem`.
Alternatively explicitly enable `Jwt:UseJwks=true` with the trusted IAM HTTPS
root URL, issuer, audience and pinned key ID. JWKS is public verification
metadata, not an authorization API. Certificate verification must not be bypassed.
This change does not implement automated production key rotation.

## Focused verification (no database)

```powershell
dotnet test services/iam-service/tests/BizConnect.IAM.IntegrationTests/BizConnect.IAM.IntegrationTests.csproj -c Release --filter FullyQualifiedName~DevelopmentSigningKeysTests
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests/BizConnect.PlatformTenant.IntegrationTests.csproj -c Release --filter FullyQualifiedName~IamJwksAuthenticationTests
```
