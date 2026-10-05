# AI Service Test Report Source

## 1. Document Metadata

| Field | Value |
| --- | --- |
| Project / Project Code | BizConnect / FA26SE021 |
| Service / Document | AI Service / AI Service Test Report Source |
| Repository branch | feature/implementation_AIService |
| Final Published Commit SHA | <TBD — authoritative SHA recorded in Phase 8 final execution result> |
| Prepared By / Reviewed By / Approved By | `<TBD>` / `<TBD>` / `<TBD>` |
| Official Test Date | `<TBD>` |
| UAT Status | N/A — not executed |

This is the canonical **self-contained factual source**, not the final Word/Excel
Report 5. External BA/SRS/database documents/templates were not supplied or read.
Requirements below derive from the supplied phase requests and inspected repository.
A committed file cannot embed its own final SHA without recursive amendment;
the Phase 8 final execution result records the authoritative published SHA.

## 2. Record of Changes and historical milestones

Dates are `<TBD>`; phase labels are implementation milestones, not approval dates.
Historical workflow totals are **not additive**.

| Phase | Scope | Historical passing workflows | Date |
| --- | --- | ---: | --- |
| 1 | Runtime/persistence foundation | 4 | `<TBD>` |
| 2 | Provider/model execution, secrets, claims | 6 | `<TBD>` |
| 3 | Tenant context/lexical RAG | 8 | `<TBD>` |
| 4 | Candidate matching/recommendation | 10 | `<TBD>` |
| 5 | Versioned prompts/advisory capabilities | 13 | `<TBD>` |
| 6 | Service JWT/internal APIs | 15 | `<TBD>` |
| 7 | Rotation/body/capacity/recovery/purge | 16 | `<TBD>` |
| 8 | Final audit/canonical docs/publication | 16, current final result below | `<TBD>` |

Phase 7 pre-checkpoint rerun: **16 passed in 48.19s**, failed 0 / skipped 0;
dependency/import/static, clean/repeat/drift, seed, real HTTP Development/Production,
two-key E2E/body/capacity, Docker and DB outage/recovery all PASS.
Checkpoint 8420f97c0e55a689ba386d3f1d50a30a595486e5 contains18 AI-only files,
parent334cc2c5ffdf715eb91f1bccc4013e548d39826a; clean after commit, not separately pushed.

## 3. Scope of Testing

Tested configuration/environment/secret masking; PostgreSQL persistence, constraints,
migration chain, model agreement, development seed; health/readiness/system info;
DB outage/startup/recovery; trusted provider/model selection and env secret
references; controlled OPENAI_COMPATIBLE HTTP transport/timeouts/errors; execution
claim/finalization/idempotency/concurrency; context normalization/chunking/versioning/
tenant isolation/simple FTS/GIN/grounding; COMPANY projections, deterministic
matching, atomic recommendation snapshots; explanation rank immutability;
transient grounded assistant; strict structured advisory engagement; service JWT/
public ring/rotation/startup fail-closed; all8 internal HTTP APIs, headers/DTOs;
raw body ceiling, provider capacity/cancel release, stale races/late finish,
maintenance/purge/history/shutdown; Docker non-root/Production docs/security.

Not tested as live external integration: real IAM service issuance/provisioning,
Internet AI provider, authoritative producer events/RabbitMQ, canonical ingress/
gateway, distributed quotas, UAT. No load/performance benchmark or penetration
test claimed. Provider concurrency assertions are not a full load test.

## 4. Test strategy, types and levels

Workflow-oriented compact suite: real isolated PostgreSQL where locks/indexes/
transactions/FTS matter; controlled local HTTP provider for protocol success/failure;
ephemeral RSA harness keys; actual Development/Production processes and image smoke.
Normal suite requires no public provider network access. Negative/security,
tenant isolation, concurrency/idempotency and recovery are grouped into broad tests.

Levels by primary workflow classification: **1 Unit, 10 Integration, 5 System**,
total 16. Mixed workflows contain pure unit assertions as well; this classification
is not a second total. Applicable types: functional, integration, service/system,
API contract, database, security/negative, concurrency/idempotency,
recovery/resilience and container/runtime. UAT: N/A — not executed.

## 5. Supporting Tools, Human Resources and Environment

| Tool | Final measured version |
| --- | --- |
| Python / pip | 3.12.15 / 25.0.1 |
| FastAPI / uvicorn | 0.142.2 / 0.54.0 |
| SQLAlchemy / asyncpg / Alembic | 2.0.54 / 0.31.0 / 1.20.0 |
| pydantic / pydantic-settings | 2.13.5 / 2.15.0 |
| HTTPX | 0.28.1 |
| pytest / pytest-asyncio | 9.1.1 / 1.4.0 |
| PyJWT / cryptography | 2.15.1 / 50.0.2 |
| PostgreSQL | 18.6, Debian 18.6-1.pgdg13+2, Linux x86_64 |
| Docker client/server | 29.6.2 / 29.6.2 |
| Git | 2.55.0.windows.3 |

Windows host with PowerShell and Docker Desktop Linux containers; Python3.12-slim
runner used because native host Python was unavailable. PEP621/setuptools,
pip editable dev installation and pip check passed. AST/import validation passed;
no configured additional lint/type tool was omitted. Legacy Docker builder emitted
a deprecation notice; pip emitted update notices. These are tooling notices,
not failed build/tests. No numeric compiler-warning or coverage claim fabricated.

Disposable owned PG18, database ai_db, role ai_user:
NOSUPERUSER, NOCREATEDB, NOCREATEROLE, NOREPLICATION. Bootstrap administrator
created only disposable AI role/databases; all application/catalog/test access
uses ai_user. No sibling/shared DB changed. Test fixtures use explicitly gated
ai_test_* disposable databases; never shared-data downgrade.

Production image app/UID1654, HTTP8080, no DB/vector/RabbitMQ server. External
read-only public key volume with two ephemeral public keys; private signing keys
remain only in harness. Controlled local OPENAI_COMPATIBLE HTTP fixture. Development
and Production configurations exercised. Temporary host mappings are non-canonical,
test resources cleaned after verification. Canonical host port UNRESOLVED;
gateway NOT ROUTED YET.

Developer / Tester / Reviewer / Approver: `<TBD>`.
UAT Representative: N/A — UAT not executed.
No Git author was inferred as a formal tester or approver.

## 6. CURRENT AUTHORITATIVE RESULT

| Measure | Final result |
| --- | --- |
| Command | python -m pytest -q -p no:cacheprovider --tb=short |
| Discovered / Passed / Failed / Skipped | 16 / 16 / 0 / 0 |
| Duration | 51.45 seconds |
| Dependency install/check; imports/AST | PASS |
| Empty DB migration; repeat upgrade; Alembic check | PASS / safe no-op / NONE |
| Seed first/second run | one disabled provider/model each; no duplicates |
| Development / Production HTTP | PASS / PASS |
| DB outage/start while down/recovery | health200/ready503; restored ready200 |
| Docker build / Production smoke | PASS / PASS |
| Security/ownership/diff checks | PASS |
| New discovered tests in Phase 8 | 0 — no test17 |
| Production code/model changes in Phase 8 | 0; no migration added/rewritten |
| Focused test change | T14 invalid/missing/zero/numeric/null jti assertions |

API/security/concurrency assertions and extra manual Docker/runtime checks are
subsets/supporting evidence, **not additional discovered tests**. Prior phase
results are HISTORY only. Formal case statistics below are separate curated
reporting cases, not automated discovery.

## 7. Current Automated Test Inventory

| ID | Exact pytest test name | Primary level | Capability | Risks/evidence covered | Final result |
| --- | --- | --- | --- | --- | --- |
| T01 | test_service_safety_workflow | System | Configuration/docs/info | No secret response, Production docs disabled, safe config/logs | PASS |
| T02 | test_readiness_workflow | System | Health/DB recovery | Real available/unavailable connection, health200 ready503→200 | PASS |
| T03 | test_persistence_migration_workflow | Integration | Migration/schema | All revision upgrades, counts, drift, constraints and internal delete protection | PASS |
| T04 | test_development_seed_workflow | Integration | Seed | Opt-in, deterministic disabled metadata, concurrent no duplicates, edits preserved | PASS |
| T05 | test_provider_selection_and_secret_policy_workflow | Unit | Selection/secret policy | Disabled/missing/mismatch rejection, HTTPS/URL validation, minimum caps, no secret cache | PASS |
| T06 | test_provider_execution_idempotency_and_failure_workflow | Integration | Provider/execution | Real controlled HTTP, claims/replay/conflict/concurrency/failures, metadata privacy | PASS |
| T07 | test_context_ingestion_version_and_retention_workflow | Integration | Context | Normalization/chunk overlap/hash, immutable version, concurrent replay, expiry/tenant isolation | PASS |
| T08 | test_context_retrieval_and_grounded_execution_workflow | Integration | Retrieval/RAG | Parameterized simple FTS/GIN, tenant/category/expiry filters, escaped bundle/fingerprint | PASS |
| T09 | test_candidate_projection_versioning_and_tenant_matching_workflow | Integration | Candidate/matching | Concurrent versions, tenant/expiry/active filters, ties/top_k, SQL-like input is data | PASS |
| T10 | test_recommendation_ranking_idempotency_and_concurrency_workflow | Integration | Recommendation | Six real claims: one winner/five duplicates, atomic result rollback, no provider calls | PASS |
| T11 | test_recommendation_explanation_preserves_ranking_and_idempotency_workflow | Integration | Explanation | Subject SHA and tenant snapshot, immutable rank/score, bounded output/persistence/replay | PASS |
| T12 | test_grounded_assistant_context_boundary_and_idempotency_workflow | Integration | Assistant | Eligible context only, transient answers, duplicate null content, secret/context separation | PASS |
| T13 | test_engagement_analysis_structured_output_and_tenant_safety_workflow | Integration | Engagement | Exact JSON/labels/no duplicate keys, invalid output fails before success, tenant/concurrency | PASS |
| T14 | test_service_authentication_and_internal_api_contract_workflow | System | Service JWT/API boundary | All 8 routes, none/HS256/signature/claims/jti, multikey/retirement, headers/schema/no mutation | PASS |
| T15 | test_authenticated_projection_and_ai_capability_integration_workflow | System | Authenticated E2E | All 8 routes, tenant versions, zero ranking calls, 3 advisory calls, safe provider failures | PASS |
| T16 | test_security_reliability_and_maintenance_hardening_workflow | System | Reliability/security | Stream byte ceiling, shared permits/cancel/timeout, stale races/late completion, purge/history/shutdown | PASS |

Test functions live in services/ai-service/tests. Exact 16 names verified by
pytest --collect-only; total unchanged. System T14 includes all required JWT
negatives, including Phase 8 jti additions. T15 tests HTTP; T16 tests controlled
resource/recovery behavior. Do not add these subsets again to discovery.

## 8. Formal Unit Cases

N = Normal; A = Abnormal; B = Boundary. These five curated cases derive from
executed assertions, including pure units embedded in integration/system tests.
They do not mean five additional pytest tests or five standalone Unit workflows.

### U01 — Public-key ring and service-token validation, including invalid token identity.

| Required field | Value |
| --- | --- |
| Case ID / Requirement | U01 / R-AUTH |
| Class / Module Name | app.auth.service_jwt.ServiceJwtVerifier |
| Function / Method | from_settings; verify |
| Description | Public-key ring and service-token validation, including invalid token identity. |
| Preconditions | Ephemeral 2048-bit RSA public files, exact issuer/audience/subject; no real IAM issuance. |
| Inputs / Test Data | Allowed A/B tokens; unknown/retired kid; wrong signer/issuer/aud; none/HS256; expired/future; missing/malformed/zero/numeric/null jti; sid/sst; duplicate/private/weak keys. |
| Expected Result | Accept exact approved identity only; invalid token401, forbidden subject403, invalid trust fails startup safely. |
| Actual Result | All auth assertions passed across eight routes; key overlap/retirement and added jti matrix passed. |
| Test Type | A |
| Status | PASS — derived from final executed evidence |
| Tester / Date | `<TBD>` / `<TBD>` |
| Defect ID | N/A |
| Notes | Pure verifier assertions are embedded in a System workflow; this formal case is not a new test. |
| Evidence mapping | T14; E05; E07 |

### U02 — Trusted model/provider selection and external credential policy.

| Required field | Value |
| --- | --- |
| Case ID / Requirement | U02 / R-PROVIDER / R-SECRET |
| Class / Module Name | app.services.model_selector.ModelSelector; app.services.secret_resolver.EnvironmentSecretResolver |
| Function / Method | select; validate_base_url; resolve; request_fingerprint |
| Description | Trusted model/provider selection and external credential policy. |
| Preconditions | ControlledRepository and externally supplied synthetic test environment secret. |
| Inputs / Test Data | Missing/disabled tenant/model/provider, mismatched provider, CHAT vs EMBEDDING, unsafe URL, token caps40/60/100 then20, missing/replaced/control-character secret. |
| Expected Result | Minimum configured cap40 then20; stable selection, REMOTE HTTPS, env-only resolution/no cache; safe allowlisted failures. |
| Actual Result | Executed T05 passed all selection, URL, limits, replacement/repr/log and fingerprint assertions. |
| Test Type | B |
| Status | PASS — derived from final executed evidence |
| Tester / Date | `<TBD>` / `<TBD>` |
| Defect ID | N/A |
| Notes | No actual provider credential or production endpoint used. |
| Evidence mapping | T05; E03 |

### U03 — Deterministic bounded normalization/chunking and grounding fingerprint.

| Required field | Value |
| --- | --- |
| Case ID / Requirement | U03 / R-CONTEXT |
| Class / Module Name | app.services.context_chunker; app.services.grounded_execution |
| Function / Method | normalize_content; chunk_content; select_bundle |
| Description | Deterministic bounded normalization/chunking and grounding fingerprint. |
| Preconditions | Settings with document3000/chunk120/overlap20 plus controlled ContextHit data. |
| Inputs / Test Data | CRLF/CR/outer spaces, whitespace/NUL/obvious secrets, oversized3001, long unbroken words, escaped delimiters, bounded rank-prefix. |
| Expected Result | Normalized LF, exact overlap, SHA256 deterministic, <=120 chars/chunk, approximate token estimate; unsafe/empty/beyond limit rejected, no partial chunk. |
| Actual Result | Executed T07/T08 passed deterministic chunk/hash/bundle and rejection assertions. |
| Test Type | B |
| Status | PASS — derived from final executed evidence |
| Tester / Date | `<TBD>` / `<TBD>` |
| Defect ID | N/A |
| Notes | Unit functions tested inside real-PostgreSQL workflows; estimates are not model usage. |
| Evidence mapping | T07,T08; E03 |

### U04 — Deterministic positive lexical rank and canonical semantic hashes.

| Required field | Value |
| --- | --- |
| Case ID / Requirement | U04 / R-MATCH / R-RECOMMEND |
| Class / Module Name | app.services.matching_service.MatchingService; recommendation_service |
| Function / Method | statement; rank; request_fingerprint; candidate_set_fingerprint |
| Description | Deterministic positive lexical rank and canonical semantic hashes. |
| Preconditions | Approved tenant COMPANY candidates, PostgreSQL simple FTS. |
| Inputs / Test Data | Profiles with differing/equal solar frequency, tenantB/inactive/expired versions, top_k1/default/max, SQL-like query text, changed subject/set. |
| Expected Result | Score DESC then external ID/version/id; positive lexical scores only, reproducible SHA, no LLM, zero matches allowed. |
| Actual Result | T09/T10 passed deterministic tie/filters/bounds/fingerprints and six-claim behavior. |
| Test Type | N |
| Status | PASS — derived from final executed evidence |
| Tester / Date | `<TBD>` / `<TBD>` |
| Defect ID | N/A |
| Notes | SQL-backed ranking is measured integration behavior; curated unit case covers ranking rules, not a mocked performance claim. |
| Evidence mapping | T09,T10; E03,E07 |

### U05 — Validate advisory output before execution success.

| Required field | Value |
| --- | --- |
| Case ID / Requirement | U05 / R-ADVISORY |
| Class / Module Name | app.services.output_validation; app.prompts.registry |
| Function / Method | PlainTextOutputValidator.validate; EngagementAnalysisOutputValidator.validate; strict_object |
| Description | Validate advisory output before execution success. |
| Preconditions | Code-owned immutable v1 prompt contracts; bounded output settings. |
| Inputs / Test Data | Plain text/CRLF, HTML/NUL/blank/over limit; all four labels; malformed/array/extra confidence/duplicate member/null rationale. |
| Expected Result | Normalized bounded plain text, exact JSON with allowed label and rationale; unsafe output rejected; no eval/exec. |
| Actual Result | T11/T12/T13 passed; invalid output stored FAILED and produced no advisory result. |
| Test Type | A |
| Status | PASS — derived from final executed evidence |
| Tester / Date | `<TBD>` / `<TBD>` |
| Defect ID | N/A |
| Notes | Derived explanation/engagement text retained; assistant output transient. No absolute injection-immunity claim. |
| Evidence mapping | T11,T12,T13; E03 |

Formal Unit statistics: **5 total / 5 passed / 0 failed / 0 blocked / 0 not run**.
LOC: N/A — not measured. KLOC: N/A — not measured. Statement/branch/function
coverage: N/A — not measured. No fabricated percentage or source-size metric.

## 9. Formal Non-Unit Cases

Round 1 means the final verified execution evidence used for this report, not
a invented manual/UAT round. Repeated commands are not automatically rounds 2/3.

### N01 — Persistence and seed

| Required field | Value |
| --- | --- |
| Case ID / Feature | N01 / Persistence and seed |
| Module / Requirement | Alembic/models/seed / R-DB |
| Description | Clean migration chain, live catalog/drift, development bootstrap. |
| Preconditions | Empty disposable PG18, ai_user owns only test AI databases. |
| Role / Caller | Deployment operator / test harness |
| Endpoint(s) | N/A (migration/seed) |
| Test Data | 5 existing revisions; deterministic disabled provider/model; edited seed display metadata. |
| Detailed Procedure | 1. Upgrade empty DB to head. 2. Repeat. 3. Compare metadata/catalog. 4. On disposable DB exercise downgrade/re-upgrade. 5. Seed twice/concurrently and preserve admin edits. |
| Expected Result | 12 tables143cols,5migs,13RESTRICTFK,0external,56CHECK12UNIQUE12PK,36indexes30unique2GIN; driftnone;1disabled provider/model. |
| Actual Result | Fresh catalog matches all values; clean/repeat/drift PASS; seed1/2 each1 disabled provider/model, no duplicates. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T03,T04; E01,E02,E04 |
| Defect ID | N/A |
| Limitations | No shared/production DB downgrade; no cross-service DB access. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N02 — Runtime health/recovery

| Required field | Value |
| --- | --- |
| Case ID / Feature | N02 / Runtime health/recovery |
| Module / Requirement | Database/create_app/health / R-RUNTIME |
| Description | Real Development/Production process liveness versus dependency readiness. |
| Preconditions | Valid external test public trust; own isolated PG, actual uvicorn/Docker process. |
| Role / Caller | Health monitor / operator |
| Endpoint(s) | GET /health, /health/ready, /api/system/info; Development docs |
| Test Data | DB online, own PG stopped, Production restart while DB down, PG restored. |
| Detailed Procedure | 1. Check three public routes/docs. 2. Stop only test PG. 3. Assert health200/ready503. 4. Restart Production while DB down. 5. Restore PG; assert ready200; check safe info. |
| Expected Result | Process lives through DB outage; readiness tracks PostgreSQL; info only service/version/environment; Prod docs404. |
| Actual Result | Development and Production actual HTTP pass all online/outage/restart/recovery assertions. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T01,T02,T16; E05,E06 |
| Defect ID | N/A |
| Limitations | No live deployment/Internet provider readiness dependency. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N03 — Provider execution and claims

| Required field | Value |
| --- | --- |
| Case ID / Feature | N03 / Provider execution and claims |
| Module / Requirement | ModelSelector/ExecutionService/OpenAiCompatibleTransport / R-PROVIDER / R-IDEMPOTENCY |
| Description | Real controlled HTTP, safe failures and transaction split. |
| Preconditions | Configured enabled tenant CHAT/model/provider; synthetic env reference, isolated PG. |
| Role / Caller | Internal application service / trusted backend |
| Endpoint(s) | Provider-backed internal advisory routes; no generic execute API |
| Test Data | Controlled success/reject/redirect/malformed/timeout/usage/cancellation, same/changed key. |
| Detailed Procedure | 1. Select DB routing. 2. Claim RUNNING then hold provider. 3. Prove no idle DB transaction. 4. Race duplicate calls. 5. Exercise failures/cancel/finalization and inspect metadata/logs. |
| Expected Result | One call per claim, metadata replay only, conflicts safe; no redirect/retry/fallback; TLS on; no raw prompt/envelope/secret persisted. |
| Actual Result | T05/T06 and advisory workflows pass transport/error/claim assertions; controlled HTTP E2E passes safe failure. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T05,T06,T11–T13; E03,E07 |
| Defect ID | N/A |
| Limitations | Real Internet AI provider NOT VERIFIED; provider/DB crash atomicity not global. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N04 — Context and lexical grounding

| Required field | Value |
| --- | --- |
| Case ID / Feature | N04 / Context and lexical grounding |
| Module / Requirement | ContextIngestionService/PostgresContextRetriever/GroundedExecutionService / R-CONTEXT / R-TENANT |
| Description | Versioned approved context, tenant filters, bounded untrusted reference blocks. |
| Preconditions | Two AI-owned tenant projections, real simple FTS/GIN, controlled provider. |
| Role / Caller | Allowlisted upstream backend, responsible for authorized minimized source text |
| Endpoint(s) | PUT context/documents; POST context/sources/deactivate; assistant/engagement |
| Test Data | Same/changed/new version; tenantB marker; inactive/expired document; escaped delimiter; no match. |
| Detailed Procedure | 1. Ingest and replay concurrently. 2. Changed immutable content must409. 3. New version replaces eligibility. 4. Retrieve same tenant/category within bounds. 5. Inspect grounding/fingerprint. 6. Deactivate/expire and prove404 before provider. |
| Expected Result | No tenant leakage/history reactivation; bound chunks/context; deterministic SHA; source content cannot close JSON data block. |
| Actual Result | T07/T08/T12/T15 pass all filters/version/grounding/privacy checks. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T07,T08,T12,T15; E03,E07 |
| Defect ID | N/A |
| Limitations | Lexical, not semantic/vector/embedding; narrow secret guard and structural injection defense only. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N05 — Candidate and recommendations

| Required field | Value |
| --- | --- |
| Case ID / Feature | N05 / Candidate and recommendations |
| Module / Requirement | CandidateProjectionService/MatchingService/RecommendationService / R-MATCH / R-RECOMMEND |
| Description | Advisory COMPANY ranking and atomic snapshots. |
| Preconditions | Real PG, two tenants, current/superseded/inactive/expired candidates. |
| Role / Caller | Allowlisted backend; business authorization upstream |
| Endpoint(s) | PUT match-candidates; POST deactivate; POST recommendations |
| Test Data | NEED/OPPORTUNITY solar query, top_k bounds, ties, empty query matches, six same-key claimers. |
| Detailed Procedure | 1. Version candidates concurrently. 2. Rank eligible tenant snapshot. 3. Repeat/change key request and selected set. 4. Race six transactions. 5. Force result unique violation and verify atomic rollback. 6. Prove zero provider calls. |
| Expected Result | One current projection; positive deterministic score, no confidence; one run/five duplicates; zero matches valid; no partial failed transaction. |
| Actual Result | T09/T10 pass exactly one winner/five duplicates, atomic rollback, no provider calls; runtime smoke recommendation PASS. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T09,T10; E03,E07 |
| Defect ID | N/A |
| Limitations | AI does not create Connections or modify Company/Membership authority. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N06 — Advisory capability contract

| Required field | Value |
| --- | --- |
| Case ID / Feature | N06 / Advisory capability contract |
| Module / Requirement | Prompt registry/explanation/assistant/engagement/output validators / R-ADVISORY |
| Description | Versioned explanation, transient assistant, strict engagement JSON. |
| Preconditions | Tenant context plus saved recommendation/result; controlled provider; v1 prompts. |
| Role / Caller | Allowlisted backend |
| Endpoint(s) | POST recommendations/explain; assistant/answer; engagement/analyze |
| Test Data | Exact subject SHA, escaped reference data, plain text, four labels, invalid/extra/HTML/duplicate JSON. |
| Detailed Procedure | 1. Explain persisted rank; compare rank/score before-after. 2. Answer using eligible context; replay no content. 3. Analyze strict JSON. 4. Assert invalid output FAILED/no derived result. 5. Inspect retained normalized derivatives versus transient inputs. |
| Expected Result | Rank unchanged; no assistant history; explanation/engagement trace+safe derivative retained; missing context blocks; output validation before success. |
| Actual Result | T11–T13 and T15 pass; controlled E2E uses exactly3 initial advisory calls and0 ranking calls. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T11,T12,T13,T15; E03,E07 |
| Defect ID | N/A |
| Limitations | Output advisory/untrusted; no absolute truth/authorization/injection immunity. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N07 — Service authentication/rotation

| Required field | Value |
| --- | --- |
| Case ID / Feature | N07 / Service authentication/rotation |
| Module / Requirement | ServiceJwtVerifier / auth middleware / R-AUTH |
| Description | RS256 service identity and public-only trust rotation. |
| Preconditions | Ephemeral RSA2048 signing harness; AI public files only; configured issuer/audience/allowlist. |
| Role / Caller | Allowed and forbidden backend service subjects; anonymous/user-token attackers |
| Endpoint(s) | All 8 /internal/ai operations |
| Test Data | Missing/malformed/none/HS256/wrong signature/issuer/aud/kid/expired/future/invalidjti/long lifetime/sid-sst; A/B overlap/retirement. |
| Detailed Procedure | 1. Try invalid matrix across all8 routes. 2. Snapshot DB/provider count. 3. Valid subject succeeds. 4. A/B overlap works. 5. Unknown/wrong-signer401. 6. RemoveA/rebuild verifier; A401/Bsuccess. 7. Invalid private/weak/duplicate trust fails startup. |
| Expected Result | 401 invalid;403 exact forbidden subject; zero unauthorized mutations/calls; startup failclosed; no token/key leak. |
| Actual Result | T14 including Phase 8 jti additions PASS; actual Production two-key smoke and invalid-trust startup PASS. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T14; E03,E05,E07 |
| Defect ID | N/A |
| Limitations | Consumer verifier only; real IAM service issuance/provisioning not implemented/verified. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N08 — Authenticated API E2E

| Required field | Value |
| --- | --- |
| Case ID / Feature | N08 / Authenticated API E2E |
| Module / Requirement | Internal integration router/DTOs/application services / R-API / R-TENANT |
| Description | All eight governed backend routes and safe HTTP boundary. |
| Preconditions | Isolated PG, approved service JWT, controlled HTTP provider, tenantA/B. |
| Role / Caller | Allowlisted test backend; upstream tenant/user authorization retained |
| Endpoint(s) | All8 internal routes plus public health/info |
| Test Data | Versioned context/candidates, recommendation/result UUIDs, same/changed keys, 3 advisory outputs, reject/malformed/timeout. |
| Detailed Procedure | 1. Context/candidate ingest/replay/conflict. 2. Recommend/replay, provider0. 3. Explain/assistant/engagement, provider3. 4. Check tenant and rank. 5. Reject mass assignment/invalid headers/nonJSON/invalid auth. 6. Exercise safe provider failures. 7. Deactivate source/candidate and verify eligibility. |
| Expected Result | Narrow exact DTOs, correlation/no-store, safe status/envelope, secrets/auth not forwarded, no generic execution relay. |
| Actual Result | T15 passes all8 integration routes,3initial provider calls; Development and Docker Production complete HTTP E2E pass. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T14,T15; E03,E05,E07 |
| Defect ID | N/A |
| Limitations | No live external IAM/provider/events/FE; tenant_id itself is not end-user authorization. |
| Notes | Curated report case, not an additional automated test or human approval. |

### N09 — Reliability, retention and container

| Required field | Value |
| --- | --- |
| Case ID / Feature | N09 / Reliability, retention and container |
| Module / Requirement | BodyLimit/ProviderCapacity/ExecutionRecovery/ProjectionMaintenance/Docker / R-HARDEN / R-DOCKER |
| Description | Bounded resource use, recovery without resend, safe purge and non-root image. |
| Preconditions | Own disposable PG; public keys; controlled blocked/failed/timeout provider; old/current/referenced rows. |
| Role / Caller | Allowed backend / operational maintenance |
| Endpoint(s) | Internal body/capacity behavior; health; no maintenance API |
| Test Data | Oversized actual/false/missing Content-Length,2permits+third wait, cancellations, stale/null/fresh/terminal rows,7-daypurgeoptin. |
| Detailed Procedure | 1. Reject actual oversized streams without effects. 2. Hold2 provider calls; third503; release/cancel and prove slots recovered. 3. Concurrent stale repair then late finish. 4. Concurrent purge preserving history/current tenants/references. 5. Enable periodic task; assert shutdown cancellation. 6. Build/run image and scan keys/servers/env. |
| Expected Result | 413/no-store, safe503capacity, bounded shared permits, staleFAILEDno replay/late success, double opt-in purge safe, app1654/HTTP8080/public-only image. |
| Actual Result | T16 PASS; image build/Production E2E/body/capacity and outage/recovery PASS; no bundled DB/vector/RabbitMQ server or private key. |
| Status | PASS — final executed evidence |
| Round 1 Result / Tester / Date | PASS / `<TBD>` / `<TBD>` |
| Round 2 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Round 3 Result / Tester / Date | N/A — no distinct formal round / N/A / N/A |
| Evidence | T16; E03,E06,E07,E08,E09 |
| Defect ID | N/A |
| Limitations | No full load/penetration test; quota process-local, retention defaultoff, provider/DB atomicity not globally guaranteed. |
| Notes | Curated report case, not an additional automated test or human approval. |

Formal Non-Unit statistics: **9 total / 9 passed / 0 failed / 0 blocked / 0 not run**.
Automated total remains16. Formal Unit 5 and Non-Unit 9 are not added to16.

## 10. Final Persistence Snapshot

Catalog counts exclude alembic_version. Five migration files exist; bookkeeping
stores only one current head row, not five applied-revision rows.

| Business table | Columns |
| --- | ---: |
| ai_providers | 10 |
| ai_models | 11 |
| ai_executions | 21 |
| ai_tenant_configurations | 8 |
| ai_context_sources | 8 |
| ai_context_documents | 10 |
| ai_context_chunks | 9 |
| ai_match_candidates | 13 |
| ai_recommendation_runs | 17 |
| ai_recommendation_results | 8 |
| ai_recommendation_explanations | 12 |
| ai_engagement_analyses | 16 |
| TOTAL | 143 |

Measured PostgreSQL18.6, ai_db/ai_user,12tables143cols5migrations,
13internal RESTRICT FKs,0external FKs,56CHECK,12UNIQUE constraints,12PK;
36indexes including30unique and2GIN. Counts include PK/unique backing indexes;
do not add UNIQUE constraints and unique indexes as separate totals.
Model/schema drift NONE; empty upgrade PASS, repeated upgrade safe no-op.
Disposable fixture downgrade/re-upgrade PASS; no shared database downgrade.
Migration file hashes preserved in Phase 8; no sixth migration.

Chain:
1. 20261004000001_initial_ai_schema
2. e07321c79577
3. 24fa3f4a7ca0
4. f65d9bfd11ff
5. 6822b9193ee8 (head)

Sources/documents/chunks are three context tables; UUID external tenant/company/
account/source identifiers remain plain identifiers, never sibling-database FKs.
Timestamp columns timezone-aware UTC. Meaningful constraints and partial indexes
protect versions/current identities/claims, positive limits, output labels/hashes,
completion ordering and prompt key/version pairing.

Development seed first and second each produce exactly1disabled provider and1
disabled model with deterministic IDs/non-resolving reference. Test verifies
concurrent idempotency and modified metadata preservation. Production opt-in
flag alone never enables seed.

## 11. Final Runtime and API Snapshot

Public GET /health, /health/ready, /api/system/info. Info only service ai-service,
version0.1.0 and environment label. Development Swagger/OpenAPI200,
**11paths/11operations**. Production /swagger, /swagger/v1/swagger.json, /redoc,
/docs, /openapi.json404. Actual HTTP processes and Production image verified.
Valid trust starts; absent/invalid trust fails before Production startup.
DB available health200/ready200; own disposable DB stopped health200/ready503;
Production starts while down; restored DB ready200. No provider readiness probe.

Eight authenticated internal routes:
- PUT /internal/ai/context/documents
- POST /internal/ai/context/sources/deactivate
- PUT /internal/ai/match-candidates
- POST /internal/ai/match-candidates/deactivate
- POST /internal/ai/recommendations
- POST /internal/ai/recommendations/explain
- POST /internal/ai/assistant/answer
- POST /internal/ai/engagement/analyze

No generic execute endpoint, direct FE business API, caller URL fetch or model/
provider/system-prompt override. Required JSON, Authorization service token and
single X-Correlation-Id. Optional Idempotency-Key 1–128 symbolic ASCII chars;
effective on4advisory/recommendation routes; ingestion uses immutable versions.
Unknown fields422; invalid headers400; nonJSON415; bodytooLarge413; missing
context404; conflicts/in-progress409; rejection/invalid output502; unavailable/
capacity503; timeout504. Safe error {code,message,correlation_id}; no raw secrets.

Upstream owns end-user authentication, business authorization and tenant access.
AI checks backend identity and tenant scope only. Approved content not authoritative
domain truth; output must be rendered as untrusted plain text.

Docker build PASS; app UID1654, HTTP8080; public-key read-only mount only; no secret/
private key baked; no PostgreSQL/vector/RabbitMQ server. Smoke covers all8 routes,
recommendation,3initial advisory calls, replay, rejection, body413,capacity503,
two-key trust, health/readiness/docs and outage/recovery.
Canonical host port UNRESOLVED, gateway NOT ROUTED YET; no shared routing changes.

## 12. Final Functional and Security Snapshot

Provider adapter OPENAI_COMPATIBLE only. Enabled tenant default CHAT model and
its enabled provider selected from DB; optional configured provider must agree.
Output cap=min of non-null trusted/requested caps. Secret env://NAME external,
no raw credential stored/cache; secret:// unsupported. REMOTE HTTPS outside Test
loopback; LOCAL may use trusted internal HTTP. URL denies userinfo/query/fragment/
other schemes. Caller never selects network destination; operational approval/
network egress controls still required. HTTPX verify=True, redirects/proxy inheritance
off; whole/per-I/O timeout30s,connect<=5s,response<=1MiB; no retry/fallback.

Execution inserts committed RUNNING then network outside DB transaction, guarded
terminal write. Metadata status/usage/correlation/hash only; no raw prompts or
provider envelopes. Same tenant/capability/key semantic SHA dedup returns metadata;
changed input/model/context/prompt conflicts. Provider/DB crash atomicity unresolved.

Context versions are immutable by normalized-content SHA; new unseen version wins,
old replay doesn't reactivate. Source deactivation blocks retrieval; not implicit
reactivation. Bounded character chunks1200/overlap150(default), cap4096chunks;
simple TSVECTOR/plainto_tsquery/ts_rank_cd,GIN indexes. Active/unexpired same-tenant
filters. Grounding chooses complete rank-prefix within8000encodedchars and hashes
chunk IDs/contentSHA/versions/order. Trusted instructions separated from escaped
untrusted JSON blocks. No vector/semantic/embedding implementation.

Candidates COMPANY only. Recommendation subjects NEED/OPPORTUNITY. Positive
lexical score DESC, external ID/version/id tie-break. Default top_k5/max20; schema
absolute1–100. No provider call; zero-match SUCCEEDED allowed. Run/results atomic,
request+selectedcandidate-set SHA; changed semantic input/current selected set
with same key conflicts. Concurrent test1winner/5duplicates.

Three prompt keys eachv1: recommendation.explanation, assistant.grounded,
engagement.analysis. Explanation requires saved-query SHA/tenant snapshot and
never updates rank/score. Validated bounded plain-text explanation derivative
persisted. Assistant requires eligible tenant context, output transient/no history;
duplicate content=null. Engagement requires context, exact JSON with only label+
rationale, LOW/MEDIUM/HIGH/UNKNOWN; normalized rationale/trace retained. Invalid
output fails before SUCCEEDED/result. No eval/exec or business authority mutation.

JWT RS256 pinned; exact issuer/audience/kid, typJWT; explicit configured issuer/aud
inProduction; controlled local convention https://localhost:5100/bizconnect.local.
RSA>=2048,publicPEM<=16KiB,ring1–16unique entries,private/weak/invalid config rejected;
ring overrides legacy pair,loaded once,rotation deploy/restart. No signing/JWKS.
sub=service exact ASCII1–100 subject allowlist; integer iat/nbf/exp,nbf=iat,lifetime
>0<=300s,skew15s,jti nonzeroUUID; sid/sst forbidden. No JWT replay-cache promise.
Final negatives including invalidjti401 and forbidden subject403 PASS; no denied
mutation/provider call/log leak.

Raw internal body262144bytes(default) range1024–4194304, counts streamed bytes
without trusting Content-Length; safe413 before business. No-store internal
success/error including unexpected500. Semaphore shared process max8(default),
range1–128,queue2s(.05–30); saturation503AI_PROVIDER_CAPACITY_EXCEEDED; cancellation/
failure/timeout release. Not cluster quota or remote-operation cancellation proof.

Stale threshold300s(range30–86400); startup bounded1000rows, RUNNING/non-null started
olderUTC only; SKIPLOCKED guarded FAILED/AI_EXECUTION_STALE_RECOVERED; fresh/null/
terminal preserved, no replay, late completion cannot win. No heartbeat/PENDING
recovery. Choose threshold above queue+provider+finalization budget.
Maintenance disabled default; interval3600s; one sequential task,cancel/joinshutdown.
Purge days0default; needs both opt-ins. Batch100docs+100candidates; updated_at old
AND inactive/expiryold. Chunk-before-doc; source/current/recent/history/referenced
candidate preserved; no execution/advisory history purge. Purged text reconstruction/
indefinite version dedup not guaranteed.

Security scan PASS: no real provider secret/JWT/private key/DB password in intended
commit; no raw auth/content log; TLS bypass0; eval/exec0 production; cross-service
DB access0/externalFK0. Harmless matches are secret rejection regexes, Bearer
construction at provider boundary, test synthetic failures and placeholder docs.
Seed secret reference is non-resolving. No unreviewed provider URL from HTTP caller.

## 13. Traceability Matrix

Requirement IDs are local report labels, not invented external SRS IDs.

| Requirement/capability | Component | Automated evidence | Formal case | Status / limits |
| --- | --- | --- | --- | --- |
| R-DB persistence/migrations/seed | models/Alembic/seed | T03,T04,E01,E02,E04 | N01 | PASS; disposable only |
| R-PROVIDER execution/transport | selector/ExecutionService/transport | T05,T06 | U02,N03 | PASS controlled provider; Internet unverified |
| R-SECRET secret minimization | resolver/metadata/logs | T05,T06,T15 | U02,N03 | PASS external references only |
| R-IDEMPOTENCY claims/snapshots | partial indexes/fingerprints | T06,T10–T13 | N03,N05,N06 | PASS; crash atomicity not global |
| R-CONTEXT normalization/RAG | chunker/retriever/grounded | T07,T08 | U03,N04 | PASS lexical; no absolute injection defense |
| R-TENANT isolation | scoped source/candidate/advisory queries | T07–T15 | N04,N05,N06,N08 | PASS AI scope; upstream authorization |
| R-MATCH lexical rank | MatchingService | T09 | U04,N05 | PASS; not probability |
| R-RECOMMEND snapshot/concurrency | RecommendationService | T10 | U04,N05 | PASS1winner/5duplicates;0provider |
| R-ADVISORY explanation | explanation/v1/validator | T11 | U05,N06 | PASS rank immutable |
| R-ADVISORY assistant | grounded assistant/v1 | T12 | U05,N06 | PASS transient/nohistory |
| R-ADVISORY engagement | engagement/v1/strict JSON | T13 | U05,N06 | PASS advisory labels |
| R-AUTH service trust | ServiceJwtVerifier | T14 | U01,N07 | PASS consumer; actual IAM issuance absent |
| R-AUTH multikey rotation | public ring/restart | T14,E05,E07 | U01,N07 | PASS overlap/retirement;externalissuer |
| R-API narrow internal HTTP | DTO/router/middleware | T14,T15 | N08 | PASS8routes;norelay |
| R-HARDEN raw body/no-store | BodyLimit/safe_error | T16,E07 | N09 | PASS413; ingress responsibilities external |
| R-HARDEN capacity | shared ProviderCapacity | T16,E07 | N09 | PASS503/release;process-local |
| R-HARDEN stale recovery | ExecutionRecovery/guarded finish | T16 | N09 | PASS;noproviderresend |
| R-HARDEN safe purge | ProjectionMaintenance | T16 | N09 | PASS double optin;reconstruction limited |
| R-DOCKER runtime/security | Dockerfile/image/public mount | E07,E08,E09 | N09 | PASS app1654;notliveproduction |
| R-RUNTIME health/docs | create_app/health/info | T01,T02,E05,E06 | N02 | PASS docsdisabledProd/DBrecovery |

## 14. Evidence Index

Evidence references describe executed commands/assertions. No screenshot/TRX/file
artifact is invented; transient harness resources are not release artifacts.

| Evidence | Area / source | Observed result | Related workflow/case | Notes |
| --- | --- | --- | --- | --- |
| E01 | python -m alembic upgrade head on empty isolated DB, repeated | PASS/no-op | T03/N01 | Final rerun after docs |
| E02 | python -m alembic check; inspect/pg_constraint/pg_index catalogs as ai_user | no new operations;12/143/5,13RESTRICT0external56CHECK12UNIQUE12PK36indexes30unique2GIN | T03/N01 | Excludes bookkeeping |
| E03 | pytest collect-only and full -q -p no:cacheprovider --tb=short |16/16, 0 failed / 0 skipped;duration section6 | all/U01–U05,N01–N09 | Current suite only |
| E04 | explicit Development seed twice and T04 concurrent/edit assertions |1disabled provider/model each;preservedmetadata | T04/N01 | No usable credentials |
| E05 | Actual uvicorn Development HTTP/OpenAPI and trust checks |11paths11ops;health/ready/info/docs200;JWTmatrixPASS | T01,T14/N02,N07 | Ephemeral public trust |
| E06 | Stop only owned PG; restart Production while unavailable; restore |health200/ready503→200 both environments | T02,T16/N02,N09 | No shared outage |
| E07 | Production image HTTP E2E with controlled provider/public A+B |all8routes;ranking0provider;3initialadvisorycalls;replay/failure/413/503PASS;docs404 | T15,T16/N08,N09 | No public provider |
| E08 | docker build; runtime pwd/os UID; image env/files/server scan |buildPASS/app1654/8080;no privatekey/secret/server | N09 | Tooling deprecation/update notices only |
| E09 | production/docs secret/TLS/eval/DB/ownership scans; git diff --check |PASS;classified harmless strings;no sibling changes | N07–N09 | Synthetic placeholders only |
| E10 | python -m pip install -e .[dev]; pip check; AST/imports; measured versions |PASS/no broken requirements | all | Linux runner, external resources cleaned |
| E11 | Source review all production modules, schema/migration agreement |No confirmed open implemented-scope defect | all | Does not imply external integration done |
| E12 | Scoped Git checkpoint/final commit/normal push and ls-remote comparison |Authoritative SHA/publication outcome in Phase 8 final execution result | N/A | Self-SHA intentionally not embedded |

## 15. Defects and Resolved Issues

No confirmed open production-code defect identified in the final implemented
scope. Phase 8 did not redesign code/schema or add a feature/migration. Found a
coverage gap: invalidjti was not explicit in auth workflow; added missing/malformed/
zero/numeric/null jti negatives to T14, keeping 16 tests. No ticket ID invented.
Earlier milestones added the implemented tenant/version/idempotency/advisory
validation and Phase 7 reliability controls; they are not new Phase 8 defects.

Verification harness issues were Windows native quoting in a temporary command;
rerun safely through Python stdin passed. No assertion was removed to make tests
green. Environment tooling notices do not imply production defects.

## 16. Current Limitations / Deferred Work

- REAL IAM SERVICE-TOKEN ISSUANCE / PROVISIONING: NOT VERIFIED / NOT IMPLEMENTED
  IN INSPECTED IAM. Inspected account issuer uses accountsub/sid/sst, incompatible
  with service contract; no IAM modification made.
- Production approved service subjects/public-key provisioning: external decision.
- REAL INTERNET AI PROVIDER: NOT VERIFIED; no authorized live endpoint/credential
  contract executed. Controlled compatibility only.
- AUTHORITATIVE AI PRODUCER EVENT CONTRACTS: NOT AVAILABLE in inspected repository
  sources; RABBITMQ AI SOURCE CONSUMER: DEFERRED. No invented event schema/consumer.
- CANONICAL HOST / GATEWAY ROUTING: UNRESOLVED / NOT ROUTED YET.
- DEPLOYMENT-WIDE INGRESS LIMIT: external infrastructure responsibility.
- DISTRIBUTED/GLOBAL PROVIDER QUOTA: not implemented; gate process-local.
- PROVIDER CALL + DATABASE ATOMICITY: not globally atomic over process/network crash;
  no automatic retry/fallback; uncertainty must be reconciled upstream.
- PHYSICAL PURGE RETENTION POLICY: deployment-configured,disabled by default;
  PURGED CONTEXT RECONSTRUCTION/indefinite version dedup not guaranteed.
- VECTOR / SEMANTIC SEARCH / EMBEDDINGS: not implemented; PostgreSQL lexical FTS.
- PROMPT-INJECTION: structural untrusted-data boundaries, not absolute immunity.
- UAT, load benchmarks, penetration testing and formal human sign-off: not executed.

These are external/deferred limitations, not falsely resolved production-code defects.

## 17. Git Snapshot and Documentation Status

Repository E:/Project/SEP490/SEP490_GFA26SE027_FA26SE021_BE,
branch feature/implementation_AIService. Starting334cc2c5ffdf715eb91f1bccc4013e548d39826a,
13modified/5untracked/0staged (allAI; globally ignored IDE file excluded).
Origin develop base3d2a98f4bd9d3b75a0232e3fb2fcf9ab48890788.
Phases1–5 checkpoint f80521115b7f2480c1b9dba870dc278997942de0.
Phase 6 checkpoint334cc2c5ffdf715eb91f1bccc4013e548d39826a.
Phase 7 checkpoint8420f97c0e55a689ba386d3f1d50a30a595486e5.
No Billing history used as AI base.

Final Published Commit SHA:
<TBD — authoritative SHA recorded in Phase 8 final execution result>

Remote branch absent at pre-publication audit. Final publication outcome is recorded
in the final execution result: normal push only, with local/remote equality,
upstream and clean worktree required before marking COMPLETE. This source cannot
claim an already-verified push before the commit containing it exists.

Canonical docs finalized:
services/ai-service/README.md; docs/AI-SERVICE-RUNBOOK.md;
docs/AI-SERVICE-INTEGRATION.md; docs/AI-SERVICE-SWAGGER-TEST-GUIDE.md;
docs/testing/AI-SERVICE-TEST-REPORT-SOURCE.md.
No additional phase Markdown or Office files. Exact Phase 8 changes: four new
canonical rootdocs, modified service README and existing auth test only.
No sibling service/gateway/shared Compose changes.

## 18. Release Readiness and Administrative Sign-off

**READY FOR CURRENT IMPLEMENTED AI SERVICE SCOPE**

**NOT VERIFIED FOR END-TO-END LIVE PRODUCTION INTEGRATION**

The16 workflow suite and actual container/runtime/persistence checks support the
implemented advisory scope, not a claim of production deployment or live external
integration. External IAM/provider/event/routing/quota/atomicity/retention/ingress
limitations remain exactly as section 16.

Prepared By / Tester / Reviewed By / Approved By: `<TBD>`.
UAT Representative: N/A — not executed.
Formal Approval Date / Release Approval: `<TBD>` / `<TBD>`.

Next action: use this Markdown with the user's three real Report5 templates to
generate actual Word/Excel deliverables; no template was supplied in Phase 8.

## REPORT 5 GENERATION INSTRUCTION

You will receive this Markdown together with the three real Report 5 templates.
Populate the templates using this Markdown as the factual source. Preserve the
original template structure and formatting. Do not read source code to invent
missing data. Keep unknown human/admin/UAT/date fields as `<TBD>` or N/A. Do not
invent LOC/KLOC/coverage. Do not fabricate Round 2/3. Do not add API/security/
RabbitMQ subsets to the automated total. Use the current final automated test
total as the authoritative current count and keep historical phase counts as
milestones only. Preserve N = Normal, A = Abnormal, B = Boundary classification
semantics in the Unit workbook. Formal curated 5 Unit / 9 Non-Unit cases do not inflate
the 16 automated workflows. Use the final execution result for the published commit
SHA and actual publication status; never recursively amend this file for its own SHA.
