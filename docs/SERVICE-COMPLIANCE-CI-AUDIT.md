# Service Compliance and CI Audit

This audit covers all ten backend components and their GitHub Actions coverage. It checks implementation
consistency against four sources:
- the repository code and tests;
- the integration and API contracts in the repository;
- the architecture docs in the repository;
- the business invariants stated explicitly in the audit brief.

Seven CI workflows were added for this audit. No production code, tests, schema, migrations or API
contracts were changed.

## 1. Baseline

| Item | Value |
| --- | --- |
| Branch | `integration/completed-services-gateway` |
| HEAD | `9a775f04e88a16bde2c7b9d42a02844e0c64a155` (`feat(audit): add comprehensive architecture pattern audit report`) |
| Working tree at start | Clean |
| Remote | `origin` → `github.com/SEP490-GFA26SE027-FA26SE021/SEP490_GFA26SE027_FA26SE021_BE` (default branch `main`) |
| Audit date | 2026-10-06 |
| Scope | Gateway, IAM, Platform & Tenant, Company & Membership, Community & Event, B2B Networking, Notification, Billing & Payment, AI, Insights & Audit; `.github/` |
| Changed by this audit | `.github/workflows/*.yml` (7 new files) and this report |

## 2. Requirement Sources

### 2.1 External authoritative sources (not provided to this agent)

The project's external business documents were not supplied to the agent that produced this audit, so
compliance against them was **not evaluated**. Their absence from the repository is **not** a finding.
Repository documentation describes the current implementation; it does not replace these documents.

| External authority | Status |
| --- | --- |
| SRS | NOT EVALUATED — AUTHORITATIVE SOURCE NOT PROVIDED TO THIS AGENT |
| BA documents | NOT EVALUATED — AUTHORITATIVE SOURCE NOT PROVIDED TO THIS AGENT |
| Database XLSX/DOCX | NOT EVALUATED — AUTHORITATIVE SOURCE NOT PROVIDED TO THIS AGENT |
| Association Registration / application form | NOT EVALUATED — AUTHORITATIVE SOURCE NOT PROVIDED TO THIS AGENT |
| Report templates | NOT EVALUATED — AUTHORITATIVE SOURCE NOT PROVIDED TO THIS AGENT |
| Gitlab Guide | NOT EVALUATED as a document. The PR Definition of Done criteria came from the items stated in the audit brief, cross-checked against `.github/pull_request_template.md` on remote branch `origin/chore/github-pr-template`. |

Questions that only those documents can answer are listed in section 4.2 as
**REQUIREMENT VALIDATION PENDING — SOURCE NOT PROVIDED**.

### 2.2 Sources used for implementation-consistency checks

| Source | Used for |
| --- | --- |
| Audit brief (explicit invariants) | Money flows, MoMo, no cross-database coupling, tenant isolation, role rules, AI advisory boundary (section 3.2) |
| `README.md` (root) | Service boundaries and database ownership as currently designed |
| `docs/PLATFORM-IAM-BILLING-CONTRACT.md` | Implemented Platform/IAM/Billing integration contract and its self-declared open decisions |
| `contracts/api/*.md`, `contracts/events/**/*.md` | API and event contracts |
| `docs/AI-SERVICE-*.md`, `services/ai-service/README.md`, `services/ai-service/docs/PLATFORM-ENTITLEMENTS.md` | AI boundary, entitlement, test database setup |
| `services/*/README.md` and `services/*/docs/*.md`, `gateway/README.md`, `gateway/docs/*.md` | Each service's current implementation status and test prerequisites |
| `docs/REPORT5-TEST-SOURCE.md` | **Testing authority only** (test inventory and execution policy) |
| `docs/ARCHITECTURE-PATTERN-AUDIT.md` | Prior audit. Its claims were re-verified independently, not adopted as evidence. |
| FE `docs/ROLE-PERMISSION-MATRIX.md` (Web and Mobile, sibling repos, read-only) | Consistency cross-check of role invariants only. No conflict found. |

## 3. Service Compliance Matrix

Legend: PASS / PARTIAL / MISSING / N/A / BLOCKED.
- **Requirement** is NOT EVALUATED for every service; see 2.1.
- **Contract consistency** measures code against code, in-repo contracts and the brief's explicit invariants.
- **Overall** uses COMPLETE / PARTIAL / SCAFFOLD / BLOCKED and describes the implemented scope; it does not
  certify business-requirement compliance.

| Service | Requirement | Contract consistency | Architecture | Security | Reliability | Tests | Docs | Overall |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Gateway | NOT EVALUATED | PASS | PASS | PASS | PASS | PASS | PASS | **COMPLETE** |
| IAM | NOT EVALUATED | PARTIAL (F-01, F-02) | PASS | PASS | PARTIAL | PASS | PASS | **PARTIAL** |
| Platform & Tenant | NOT EVALUATED | PASS | PASS | PASS | PASS | PASS | PASS | **COMPLETE** |
| Company & Membership | NOT EVALUATED | PARTIAL (F-01) | PASS | PASS | PARTIAL | PASS | PASS | **PARTIAL** |
| Billing & Payment | NOT EVALUATED | PARTIAL (F-03, blocked dependency) | PASS | PASS | PASS | PASS | PASS | **COMPLETE** (event-fee flow BLOCKED by Community & Event) |
| Notification | NOT EVALUATED | PARTIAL (F-02, consumer side missing in IAM) | PASS | PASS | PASS | PASS | PASS | **COMPLETE** (implemented email scope) |
| AI | NOT EVALUATED | PASS | PASS | PASS | PASS | PASS | PASS | **COMPLETE** (implemented scope) |
| Community & Event | NOT EVALUATED | N/A | MISSING | N/A | N/A | MISSING | PARTIAL | **SCAFFOLD** |
| B2B Networking | NOT EVALUATED | N/A | MISSING | N/A | N/A | MISSING | PARTIAL | **SCAFFOLD** |
| Insights & Audit | NOT EVALUATED | N/A | MISSING | N/A | N/A | MISSING | PARTIAL | **SCAFFOLD** |

### 3.1 Evidence per service

**Gateway (Ocelot 24, .NET 8).**
- Routes for every service prefix. Public requests to `/api/internal/*` are rejected before proxying (`PublicInternalApiBoundary`).
- Authorization and `X-Correlation-ID` are forwarded and proxy headers sanitized. CORS uses an exact allowlist; rate limiting is opt-in.
- CQRS is not applicable to a reverse proxy. The ASP.NET Core/Ocelot middleware pipeline is the chain of responsibility.
- 20 tests use controlled downstreams.

**IAM.**
- RS256 JWTs with live session, security-stamp and MFA checks. Clean Architecture with MediatR 12.4.1: 35 commands, 15 queries, 50 handlers.
- One documented exception: the machine-to-machine `PlatformTenantAccessController` injects its integration processor directly (INFO-01).
- Invariants verified in code (section 3.2): one active role per account, `BUSINESS_OWNER` only at COMPANY scope, no custom Company RBAC.
- Transactional outbox is present.
- **Consistency findings:**
  - The email adapters are `Unconfigured…MessageSender` while Notification exposes the matching endpoint (F-02).
  - The `BusinessOwnerAccess*V1` inbox receiver has no transport invoking it (F-01).
- 44 tests (9 unit, 35 integration) on real PostgreSQL.

**Platform & Tenant.**
- Consistent with `docs/PLATFORM-IAM-BILLING-CONTRACT.md`:
  - Owner-scoped initial billing and payment intent.
  - AA PREPARE/ACTIVATE/REVOKE over signed service JWTs.
  - Billing invoice-status inbox with PAID re-verification, bounded retry and DLQ.
  - Live IAM authority with no cached roles; the operational gate requires Tenant ACTIVE and exactly one current term.
- MediatR: 43 commands, 34 queries, 77 handlers.
- The contract's self-declared open decisions are in 4.2 (RVP-01).
- 21 tests, including the PostgreSQL verification set.

**Company & Membership.**
- Business registration review, company profile, membership catalog, applications, invitations, approval with Billing fee invoice, lifecycle, contacts, tags, organization units, member offers, and a Billing inbox consumer.
- MediatR: 56 commands, 45 queries, 101 handlers.
- No cross-database FK (asserted by a test: `externalForeignKeys == 0`).
- Company→AI smart context is an operator-only sync (`--sync-ai-context`) with no HTTP export.
- **Consistency finding:** `BusinessRegistrationApproved` outbox rows are written but there is no publisher, while `OwnerAsync` requires IAM `BUSINESS_OWNER@COMPANY` (F-01).
- The team's documented deferred / NOT DEFINED items are in 4.2 (RVP-02).
- 21 tests (5 unit, 16 integration/system, including 3 broker workflows).

**Billing & Payment.**
- `InvoiceSourceType { PLATFORM_SUBSCRIPTION, MEMBERSHIP_FEE, EVENT_FEE }` and `PaymentProvider { MOMO }`.
- Refunds are a `Refund` lifecycle, not an invoice source.
- MoMo request HMAC, signed responses and HMAC IPN are implemented. Browser redirects never establish payment. AMQP outbox is present.
- MediatR: 29 commands, 19 queries, 48 handlers.
- **Consistency finding:** `EVENT_FEE` is modelled, but no producer API exists because Community & Event is a scaffold (F-03).
- 19 tests (5 unit, 14 integration/system).

**Notification.**
- Email core for `EMAIL_VERIFICATION`, `PASSWORD_RESET` and `ASSOCIATION_STAFF_INVITATION`.
- AES-GCM credential envelope, admin API limited to SYSTEM SUPER_ADMIN @ PLATFORM (live IAM check), internal delivery endpoint with a dedicated IAM service credential and key rotation, durable delivery claim, no raw token persistence.
- MediatR: 6 commands, 4 queries, 10 handlers. Background delivery is not forced through MediatR, by design.
- The README marks external SMTP as BLOCKED because the credential was not supplied; this is operational.
- Unused push, in-app, preference and schedule tables: RVP-04.
- 26 tests.

**AI (Python 3.12 / FastAPI).**
- CQRS style: frozen command/query dataclasses and handlers under `app/application/features/`.
- Advisory only:
  - Its only outbound HTTP is the LLM provider adapter. No Billing, Company or IAM write calls.
  - The docs state output "does not create Connection or approve Membership".
  - Platform entitlement gates access; it never grants financial or business authority.
- Two-key service authentication, token budgets, isolated test databases.
- Items documented as not implemented: RVP-03.
- 32 tests using a controlled provider (no live LLM).

**Community & Event, B2B Networking, Insights & Audit.**
- Only `Program.cs`, `SystemController`, DI stubs and an empty DbContext. Each README says "foundation only; business behavior is not implemented".
- 2 placeholder tests each (DI registration and health).
- REPORT5 §3.2 marks them out of test scope.
- Delivery status, not a severity finding: INFO-02.

### 3.2 Business invariants (explicitly stated in the audit brief)

| Invariant | Result | Evidence |
| --- | --- | --- |
| Exactly 3 money flows | **HOLDS in the model**. Flow 3 has no producer yet (F-03). | `InvoiceSourceType` has exactly 3 members. `CK_Invoice_source_type` and `CK_Invoice_charge_parties` constrain parties (payer `TENANT`/`COMPANY`, payee `PLATFORM`/`TENANT`). |
| Refund/reversal is lifecycle, not a 4th flow | **HOLDS** | `Refund` and `RefundStatus` lifecycle; not an `InvoiceSourceType`. |
| MoMo is the payment provider | **HOLDS** | `PaymentProvider { MOMO }`; no other provider referenced. |
| No cross-database FK/query coupling | **HOLDS** | No service's runtime config or code references another service's database. Company test asserts 0 external FKs. The contract uses external IDs only. |
| Tenant isolation | **HOLDS (by design and tests; not exhaustively proven)** | Live IAM path-scope checks (Platform, Company, Notification), owner-scoped Platform payment launch, AI tenant entitlement. No tenant claims are trusted from tokens or headers. |
| `BUSINESS_OWNER` fixed at COMPANY scope | **HOLDS** | `ScopeRules`: `"BUSINESS_OWNER" => scope.Type == ScopeType.COMPANY`. |
| No Business Staff / custom Company RBAC | **HOLDS** | `ScopeRules`: COMPANY is never a CUSTOM owner or staff target. IAM invitations are TENANT/UNIT only. FE matrices agree. |
| Association custom staff/roles only | **HOLDS** | `iam.roles.manage` and `iam.role_permissions.manage` are TENANT-scope only (`IamAuthorizationCatalog`). |
| Max one ACTIVE role assignment per account | **HOLDS** | `ActiveRoleAssignmentPolicy` plus DB partial unique index `ux_account_role_assignment_one_active` (`status = 'ACTIVE'`). |
| AI is advisory only / not financial authority | **HOLDS** | No AI write integration with Billing, Company or IAM. Advisory outputs only. |

No implementation contradicts these invariants.

## 4. Findings and Requirement Status

### 4.1 Implementation-consistency findings

Every finding below comes from code, in-repo contracts, or the brief's explicit invariants.

| ID | Service | Source (code / contract / invariant) | Current implementation | Severity | Recommendation |
| --- | --- | --- | --- | --- | --- |
| F-01 | IAM + Company | IAM contract `BusinessOwnerAccessGrantedV1` and its hardened `InboxReceiver`; Company `IamAuthentication.OwnerAsync` requires IAM `BUSINESS_OWNER@COMPANY`; Company runbook step 4 says the publisher and IAM consumer are **NOT IMPLEMENTED** | Company writes `BusinessRegistrationApproved` outbox rows but has **no outbox publisher**. IAM's receiver is registered but **no transport invokes it**. Nothing in code ever grants the role that Company's owner endpoints require, so the implemented flow is internally inconsistent. | P1 | Implement the Company outbox publisher and an authenticated IAM broker consumer that calls the existing `InboxReceiver`. Until then, document an operator provisioning procedure. |
| F-02 | IAM + Notification | Notification implements `POST /api/internal/email-deliveries` for IAM's `EMAIL_VERIFICATION` / `PASSWORD_RESET` / `ASSOCIATION_STAFF_INVITATION`. IAM issues verification, reset and invitation tokens. | IAM registers only `UnconfiguredAccountActionMessageSender` and `UnconfiguredAccessInvitationMessageSender` (README: "explicitly unconfigured external adapter"). The tokens IAM's own flows depend on cannot reach users through the implemented Notification endpoint. | P1 | Add the IAM HTTP adapter for Notification's internal endpoint, using the dedicated service credential. Supply SMTP credentials outside source control. |
| F-03 | Billing + Community & Event | Brief invariant: money flow 3 (Business → Association event fee) | Billing models `EVENT_FEE` (enum, charge rules, check constraints), but there is no producer API or flow. Community & Event is a scaffold, and unlike membership fees there is no internal event-fee invoice contract. | P1 (BLOCKED by dependency) | Implement once Community & Event exists. Mirror the membership-fee internal contract. |
| F-04 | Docs | Root README vs current code; AI runbook vs AI tests | Root README still says "a Python/FastAPI AI placeholder" and "eight scaffold services". The AI runbook lists 22 `ai_test_*` databases; the tests use 29. | P3 | Refresh both documents. CI derives the database list from the tests. |
| F-05 | Billing, Company, scaffolds | Security hygiene: no hardcoded credentials | Five `appsettings.Development.json` files embed local development database passwords. They match the `.env.example` placeholders and are Development-only. IAM uses a `<YOUR…>` placeholder. | P3 | Prefer user-secrets or environment variables for local development, as IAM does. |
| F-06 | Repository process | PR Definition of Done (audit brief) | The PR template exists only on the unmerged branch `origin/chore/github-pr-template`. | P3 | Merge the PR template branch. It was not modified by this audit. |
| F-07 | Company & Membership (tests) | REPORT5 §4.3 pass criterion | One local full run on a loaded Docker Desktop host had an Npgsql read timeout in `RiskWorkflowTests.InvitationTraceabilityTerminalDecisionsAndRollback`. It passed when rerun alone. | P3 | Monitor in CI. If it recurs, review the fixture timeouts (`Timeout = 2`). No test was changed. |
| INFO-01 | IAM | Architecture standard (MediatR for completed .NET services) | `PlatformTenantAccessController` delegates to Infrastructure `PlatformTenantAccessProcessor` (machine integration adapter with an inbox fence). | INFO | Keep. Documented integration adapter exception. |
| INFO-02 | Community & Event, B2B Networking, Insights & Audit | Delivery status | Scaffolds only: no business behavior, CQRS, persistence model or meaningful tests. Whether specific features are required: REQUIREMENT VALIDATION PENDING. | INFO (status: SCAFFOLD) | Track as unfinished teammate services. See section 7. |

### 4.2 REQUIREMENT VALIDATION PENDING — SOURCE NOT PROVIDED

Repository documents raise these questions, but only the external BA/SRS/XLSX can settle them. They carry no
severity and must not be implemented from guesses.

| ID | Service | Question | Where it is raised in the repository |
| --- | --- | --- | --- |
| RVP-01 | Platform + Billing | Refund/reversal → subscription grace/revocation; PAST_DUE/SUSPENDED policy; free/auto-renew policy; export contents; support execution/auditing; usage collectors | `docs/PLATFORM-IAM-BILLING-CONTRACT.md`, "Remaining decisions" |
| RVP-02 | Company & Membership | Withdraw; renewal fee obligation; upgrade/downgrade fee recalculation; refund→Membership policy; concurrent same-tenant applications; information-request deadline; reapplication after rejection; duplicate invitation/competing-source policy; legal re-verification; binary storage adapter | Company README "Deferred / NOT DEFINED"; FE-integration guide |
| RVP-03 | AI (+ IAM) | Direct SUPER_ADMIN user authorization in AI; real IAM service-token issuance/provisioning; OCR for image-only PDFs | AI README and runbook (marked NOT IMPLEMENTED) |
| RVP-04 | Notification | Whether push, in-app, preference or schedule behavior is in scope (tables exist; only email is implemented) | Notification schema and README |
| RVP-05 | Gateway | Frontend CORS origin; production rate-limit values | Root README, Gateway README ("not defined") |
| RVP-06 | All | Field-level validation, database column definitions, Association Registration form fields, and report-template conformance | No external source provided |

### 4.3 NOT EVALUATED

The following were not evaluated, because their authoritative sources were not provided to this agent:
compliance with the SRS, BA documents, Database XLSX/DOCX, Association Registration form, report templates,
and the Gitlab Guide as a document.

## 5. GitHub Actions Matrix

Before this audit, **no branch contained any GitHub Actions workflow**. The only `.github/` content in any
remote branch is the PR template on `origin/chore/github-pr-template`.

| Service | Existing Workflow | Build | Tests | Final CI Status |
| --- | --- | --- | --- | --- |
| Gateway | none → **added** `gateway-ci.yml` | `dotnet build` | 20 | **LOCAL VALIDATION PASS** |
| IAM | none → **added** `iam-ci.yml` | `dotnet build` | 44 (real PostgreSQL) | **LOCAL VALIDATION PASS** |
| Platform & Tenant | none → **added** `platform-tenant-ci.yml` | `dotnet build` | 21 (incl. PostgreSQL verification) | **LOCAL VALIDATION PASS** |
| Company & Membership | none → **added** `company-membership-ci.yml` | `dotnet build` + runtime images + probe | 21 | **LOCAL VALIDATION PARTIAL** (see 6.1) |
| Billing & Payment | none → **added** `billing-payment-ci.yml` | `dotnet build` + Company build + runtime images | 19 | **LOCAL VALIDATION PARTIAL** (see 6.1) |
| Notification | none → **added** `notification-ci.yml` | `dotnet build` | 26 (real PostgreSQL) | **LOCAL VALIDATION PASS** |
| AI | none → **added** `ai-ci.yml` | `uv sync --locked` | 32 (real PostgreSQL) | **LOCAL VALIDATION PASS** (Linux container) |
| Community & Event | none | n/a | 2 placeholders | **CI BLOCKED — service incomplete** |
| B2B Networking | none | n/a | 2 placeholders | **CI BLOCKED — service incomplete** |
| Insights & Audit | none | n/a | 2 placeholders | **CI BLOCKED — service incomplete** |

No workflow has run on GitHub yet, so **no "GITHUB ACTIONS PASS" is claimed**. The first remote run on push
or pull request is the evidence.

**Why the three scaffolds are CI BLOCKED.** Each builds and passes two placeholder tests: DI registration and
`/health` without a database. A green workflow would imply validation of a service with no business
behavior. Add each workflow, using the same pattern as `gateway-ci.yml`, when the service gains real
features and tests.

### 5.1 PR Definition of Done alignment

| DoD item (audit brief / PR template) | CI evidence after this audit |
| --- | --- |
| Code follows project conventions | Every .NET service builds with the repository `Directory.Build.props` (`EnforceCodeStyleInBuild=true`, Nullable, C# 12). No linter or formatter beyond that exists in the repo, and none was added. |
| Unit and integration tests pass | Each workflow runs the full service suite. A failure fails the job. Tests are never filtered or skipped, matching the runbooks' "never skip" policy. |
| No sensitive data or hardcoded secrets | Workflows contain no credentials. Database passwords are generated per run with `openssl rand`, masked with `::add-mask::`, and stored only in the runner temp directory. `permissions: contents: read`; no `secrets.*` used. |
| Documentation exists | Not CI-enforced. Documentation status is in section 3. |
| CI/CD pipeline passes | Available once workflows run on GitHub. Path filters scope each workflow to its service and shared inputs. |
| Changes do not break existing flows | Cross-service dependencies are covered: Company CI also triggers on Billing changes and Billing CI on Company changes, because each one's E2E tests consume the other's runtime. |

## 6. Workflows Added/Changed

All workflows have these properties:
- `runs-on: ubuntu-24.04`.
- Triggers: `push` to `main`, `develop` and `integration/**`; `pull_request`; `workflow_dispatch`. Push and PR use path filters.
- `permissions: contents: read`.
- Per-ref concurrency with cancel-in-progress.
- `actions/checkout@v4`.
- .NET workflows use `actions/setup-dotnet@v4` with `8.0.x`, then `dotnet restore`, `dotnet build --no-restore`, `dotnet test --no-build`.

| File | Service | Path filters (besides own workflow file) | Build command | Test command | Dependencies provisioned | Reason |
| --- | --- | --- | --- | --- | --- | --- |
| `.github/workflows/gateway-ci.yml` | Gateway | `gateway/**`, `Directory.Build.props` | `dotnet build gateway/BizConnect.Gateway.sln --no-restore` | `dotnet test gateway/BizConnect.Gateway.sln --no-build` | None (controlled downstreams) | No CI existed |
| `.github/workflows/iam-ci.yml` | IAM | `services/iam-service/**`, `deploy/postgres/init/**`, `Directory.Build.props` | `dotnet build services/iam-service/BizConnect.IAM.sln --no-restore` | `dotnet test … --no-build` with `IAM_TEST_DB_CONNECTION` | Disposable `postgres:18` started with the repository's `deploy/postgres/init` script (non-superuser `iam_user` owns `iam_db`) | Persistence tests require PostgreSQL and fail rather than skip without it |
| `.github/workflows/notification-ci.yml` | Notification | `services/notification-service/**`, `deploy/postgres/init/**`, `Directory.Build.props` | `dotnet build services/notification-service/BizConnect.Notification.sln --no-restore` | `dotnet test … --no-build` with `NOTIFICATION_TEST_DB_CONNECTION` | Same PostgreSQL bootstrap (`notification_db` / `notification_user`, enforced by the fixture) | Same |
| `.github/workflows/platform-tenant-ci.yml` | Platform & Tenant | `services/platform-tenant-service/**`, `deploy/postgres/init/**`, `Directory.Build.props` | `dotnet build services/platform-tenant-service/BizConnect.PlatformTenant.sln --no-restore` | `dotnet test … --no-build` with `ConnectionStrings__DefaultConnection` | Same PostgreSQL bootstrap, plus `platform_tenant_db_test` owned by `platform_tenant_user` | Without it, `[PostgreSqlFact]` tests silently skip |
| `.github/workflows/company-membership-ci.yml` | Company & Membership | `services/company-membership-service/**`, `services/billing-payment-service/**`, `deploy/docker-compose.yml`, `deploy/postgres/init/**`, `Directory.Build.props` | `dotnet build services/company-membership-service/BizConnect.CompanyMembership.sln --no-restore`; `docker build` → `bizconnect-company-phase7:20261004` and `bizconnect-billing-phase7:20261004`; `dotnet build` Billing compose probe from tracked `tests/Shared/BillingRuntimeProbe.cs.txt` (`COMPANY_PHASE6_BILLING_PROBE`) | `dotnet test … --no-build` | Fixtures start disposable `pgvector/pgvector:pg18`, RabbitMQ and canonical Compose through the runner's Docker | Broker workflows require these runbook prerequisites and fail without them |
| `.github/workflows/billing-payment-ci.yml` | Billing & Payment | `services/billing-payment-service/**`, `services/company-membership-service/**`, `deploy/docker-compose.yml`, `deploy/postgres/init/**`, `Directory.Build.props` | `dotnet build` Billing and Company solutions; `docker build` Billing and Company images; `docker tag` Billing Phase7 → `bizconnect-billing-phase6-rabbitmq:20261004` | `dotnet test … --no-build` with `BILLING_COMPANY_READONLY_ROOT=$GITHUB_WORKSPACE` | Fixtures start disposable `pgvector/pgvector:pg18` and RabbitMQ (Testcontainers) | R3 requires the current Billing image, the Phase6 alias it inspects and restores, and read-only built Company binaries/image |
| `.github/workflows/ai-ci.yml` | AI | `services/ai-service/**`, `deploy/postgres/init/**` | `actions/setup-python@v5` (3.12), `astral-sh/setup-uv@v6`, `uv sync --locked --extra dev --python 3.12`, `uv pip check` | `uv run --no-sync python -m pytest -q -p no:cacheprovider --tb=short` with `AI_ENVIRONMENT=Test`, `AI_TEST_ISOLATED_DB=true`, `AI_TEST_DB_CONNECTION` | Same PostgreSQL bootstrap. `ai_test_<workflow>` databases owned by `ai_user` are derived from the test sources (29 today). No Ollama or live LLM: tests use the controlled provider. | No CI existed; integration tests require disposable databases |

The existing PR template and every other file were left untouched. No workflow was modified, because none existed.

### 6.1 Local validation evidence

Validation used the CI toolchain where possible. The .NET 8 SDK (8.0.425, runtime 8.0.31) was installed in an
isolated temporary location; the machine default is SDK 10.

| Check | Result |
| --- | --- |
| YAML/schema lint: `actionlint` 1.7.12 with `shellcheck` 0.11.0 on all 7 workflows | **exit 0** (after renaming one unused loop variable flagged by SC2034) |
| Restore + `build --no-restore` with SDK 8.0.425: Gateway, IAM, Platform, Company, Billing, Notification | **6/6 succeeded, 0 warnings, 0 errors** |
| Gateway tests (SDK 8) | **20/20 passed** |
| PostgreSQL bootstrap script (same commands as the workflows; host port 55432 locally) | Init script created 9 non-superuser roles and databases; `platform_tenant_db_test` and 29 `ai_test_*` databases provisioned |
| IAM tests (SDK 8, disposable PostgreSQL) | **44/44 passed** (9 unit, 35 integration) |
| Notification tests (SDK 8, disposable PostgreSQL) | **26/26 passed** (9 unit, 17 integration) |
| Platform & Tenant tests (SDK 8, disposable PostgreSQL) | **21/21 passed, 0 skipped** |
| AI on Linux (`python:3.12-slim`, `uv sync --locked --extra dev`, `uv pip check`, pytest) | **32/32 passed** |
| AI on the Windows host | 31/32. `test_provider_execution_idempotency_and_failure_workflow` expects connection-refused on `127.0.0.1:1`; Windows retries refused connects for about 2 s and reports a timeout instead. This is a host artifact: the same test passes on Linux, which is the CI platform. |
| Company tests (SDK 8), excluding the 3 `RabbitMqWorkflows` | 17/18 on the first run. One timing failure (F-07), which passed on rerun. |
| Billing tests (SDK 8), excluding R3 (`AmqpsWorkflow`) | **18/18 passed** (5 unit, 13 integration; disposable pgvector/pg18 and Testcontainers RabbitMQ) |

**Not locally verifiable (hence LOCAL VALIDATION PARTIAL for Company and Billing):**
- The Docker daemon here cannot reach any registry (Docker Hub and MCR both return EOF), and no `mcr.microsoft.com/dotnet` base images are cached. The four `docker build` steps could therefore not be executed. The existing local Phase6/7 images predate HEAD, so they cannot validate current code.
- Company's `CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence` and Billing's R3 add a temporary CA to the CurrentUser Root store. On Windows that opens a GUI trust dialog, and the runbook requires manual approval. GitHub's Linux runners have no such dialog; .NET supports the CurrentUser Root store on Linux.

The local filters above were used only for this local evidence. **The workflows run the full, unfiltered suites.**

## 7. Remaining Blockers

1. **Community & Event (SCAFFOLD).** No event or community lifecycle, persistence model or tests. This blocks money flow 3 (F-03). CI BLOCKED.
2. **B2B Networking (SCAFFOLD).** No connection or matching behavior. CI BLOCKED.
3. **Insights & Audit (SCAFFOLD).** No audit or insight projections. CI BLOCKED.
4. **BUSINESS_OWNER provisioning (F-01).** Company publisher and IAM consumer transport are missing.
5. **IAM → Notification email delivery (F-02)** and the external SMTP credential.
6. **First GitHub-hosted run** of all seven workflows, especially the Docker-heavy Company and Billing workflows (image builds, compose, AMQPS on Linux).
7. **Business-requirement validation.** Pending external sources (sections 4.2 and 4.3).

## 8. Final Verdict

**COMPLETED SERVICES READY** (implemented scope consistent and tested; CI added; business-requirement compliance NOT EVALUATED):
- Gateway, Platform & Tenant, Notification (implemented email scope), AI (implemented scope).
- Billing & Payment: flows 1 and 2 implemented; flow 3 blocked by Community & Event.

**UNFINISHED SERVICES**
- PARTIAL: IAM (F-01, F-02), Company & Membership (F-01).
- SCAFFOLD: Community & Event, B2B Networking, Insights & Audit.

**FINDINGS**
- P0: none.
- P1: F-01, F-02, F-03 (blocked dependency).
- P2: none.
- P3: F-04, F-05, F-06, F-07.
- INFO: INFO-01, INFO-02.

**REQUIREMENT STATUS**
- SRS/BA/DB/registration/report-template compliance: NOT EVALUATED — AUTHORITATIVE SOURCE NOT PROVIDED TO THIS AGENT.
- RVP-01 to RVP-06: REQUIREMENT VALIDATION PENDING — SOURCE NOT PROVIDED.

**CI GAPS**
- Seven workflows added. None has run on GitHub yet.
- Company and Billing: LOCAL VALIDATION PARTIAL (image builds and 4 Docker/AMQPS broker tests not locally executable).
- Community & Event, B2B Networking, Insights & Audit: CI BLOCKED — service incomplete.
- PR template not merged into the working branches (F-06).
