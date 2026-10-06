# PlatformTenant Schema Decisions

PT-Fix 6B update (2026-10-04): implementation of the two Outbox claim/lease fields below
is explicitly approved. Central Database Design synchronization is still pending.
This approval does not resolve the separate PT-Fix 4B decisions recorded below.

## PT-Fix 6B: approved Outbox claim/lease implementation extension

| Internal field | PostgreSQL column | Purpose |
|---|---|---|
| ClaimToken: Guid? | claim_token uuid NULL | Unique ownership token per claim/reclaim, distinct from EventId/CommandId |
| LeaseUntil: DateTimeOffset? | lease_until timestamptz NULL | Durable expiry permitting recovery after abandonment |

Migration `20261003132802_AddOutboxClaimLease` adds only these two nullable columns.
Existing records receive null values; no data rewrite, status change, extra index or
removal of NextAttemptAt / PT-Fix 4B fields is part of this migration. Historical migrations
are unchanged. These fields are not API/OpenAPI/FE fields or integration payload fields.
Statuses remain PENDING, PUBLISHED and FAILED; no PROCESSING status is introduced.

ClaimDue uses parameterized PostgreSQL `FOR UPDATE SKIP LOCKED`, ordered by
OccurredAt then EventId. The short transaction selects eligible IAM Prepare/Activate
rows, persists a fresh token and expiry for each, and commits before returning.
No database transaction or row lock spans IAM HTTPS. Billing and unknown event types
remain outside this dispatcher. Existing `(status, occurred_at)` index is retained;
no additional index is justified by correctness, and production-scale tuning is not claimed.

Eligibility preserves PT-05: PENDING or transient FAILED/date, due, below retry limit,
and unclaimed or expired. FAILED/null remains terminal even if the retry limit increases.
An exhausted transient row stays persisted and may become eligible if the limit increases.

All three completion paths atomically compare EventId AND current ClaimToken. Affected
rows=1 means Completed; 0 means ClaimLost, with no write. Success, transient failure and
terminal failure clear both claim fields; retry classification/backoff are unchanged.
Expiry allows reclaim; replacement of the token revokes the old owner's completion rights.
Expiry alone does not reject completion if the token has not yet been replaced.

`OutboxProcessor:LeaseSeconds` defaults to 30 and must be strictly greater than
`PlatformIntegration:TimeoutSeconds` (default 10) plus a 5-second safety margin; upper bound
3600. Each cycle handles at most BatchSize (default 20), but claims only ONE message
immediately before each call. There is no prefetched sequential batch and no lease renewal.
The dispatcher also checks remaining lease budget before starting a call. Completion
storage failure or caller cancellation leaves the claim recoverable after expiry.

Delivery remains **at least once**, never exactly once. A remote success followed by
local failure/crash can be redelivered after expiry with the SAME CommandId/EventId.
AlreadyApplied is success; downstream IAM idempotency remains mandatory. Worker clocks
must be synchronized. Arbitrary process pauses, clock skew and uncertain remote completion
can outlast a lease; the token fences database completion, not remote execution.

### Deployment and rollback safety

Mixed-version workers are NOT safe: old dispatchers ignore claims. Safe sequence:

1. Stop/disable all old IAM dispatcher instances and drain their in-flight calls.
2. Apply the additive migration to the intended database.
3. Deploy claim-aware workers with validated timeout/lease settings.
4. Enable the dispatcher.

For rollback, stop/drain workers first. Do not run legacy dispatchers alongside claim-aware
workers or drop live claim state. Migration Down is not used during this verification.
Only `platform_tenant_db_test` was authorized for applying the migration in PT-Fix 6B.
See [PostgreSQL verification](POSTGRESQL_VERIFICATION.md) for executed evidence and limits.

## PT-Fix 4B scope (historical decision record)

PT-Fix 4B characterizes existing Platform & Tenant Service behavior; it does not
approve a schema change or replace the approved Database Design / `Database_Service.docx`.
The five fields below are **current implementation extensions pending architecture approval**.
Their presence in code, migrations, tests or API documentation is not evidence of canonical approval.
No columns, EF mappings, model snapshots, migrations or public response shapes are changed by 4B.
Only `platform_tenant_db` is owned here; no IAM or Billing database access is involved.

## TenantSubscription extensions

The supplied canonical persistent fields are SubscriptionId, TenantId, PlanVersionId,
Status, StartsAt, EndsAt, AutoRenew, BillingInvoiceId, CreatedAt, UpdatedAt and Version.
It does not list the following four fields. Approval is still required for each field.

| Field | Current purpose and runtime dependency | API dependency | Why unsafe to remove / canonical mismatch |
|---|---|---|---|
| Operation | Historical/business discriminator: INITIAL, RENEW, CHANGE_PLAN. Payment handling, provisioning, onboarding reads and term transitions distinguish initial from future terms. | SubscriptionResponse.operation and invoice-request event operation preserve the requested classification. | Not merely create-time metadata. Current runtime rereads it; historical intent cannot always be derived from plan/version history. Canonical schema omits this discriminator. Approval pending. |
| CancelAtPeriodEnd | Persists explicit cancellation intent while ACTIVE; blocks creating a next term; FinishTerm selects CANCELLED instead of EXPIRED. | SubscriptionResponse.cancelAtPeriodEnd shows a scheduled cancellation before it takes effect. | AutoRenew=false is also normal behavior, so it cannot substitute for intent. Canonical fields have no approved equivalent intent representation. Approval pending. |
| CancellationReason | Saves the validated cancellation reason; an idempotent retry preserves the first reason. It does not decide term transitions. | Cancel input requires reason; SubscriptionResponse.cancellationReason returns persisted history. | Removing it loses existing historical/API values. The supplied SRS does not separately establish historical reason persistence: this is implementation-added, API-visible behavior, not a claimed canonical requirement. Approval pending. |
| CancelledAt | Stores pending cancellation processing time, or effective end-of-term cancellation time. It does not drive transition eligibility. | SubscriptionResponse.cancelledAt exposes the cancellation timestamp. | UpdatedAt is not equivalent when a worker is late; EndsAt is not equivalent for pending cancellation. There is no separate subscription status-history table; TenantStatusHistory is not subscription history. Canonical schema omits this metadata. Approval pending. |

### Operation and initial/future terms

- INITIAL is created by onboarding approval as PENDING_PAYMENT. Verified payment
  moves the Tenant into provisioning; complete provisioning activates the initial term.
  Initial activation establishes the actual initial period. The scheduled-term worker
  must not treat a paid INITIAL pending subscription as a future term.
- RENEW requires the target version to belong to the same PlatformPlan under current validation.
  A newer version of that same plan is allowed.
- CHANGE_PLAN requires a different PlanVersion under current validation. This can
  also be a newer version of the same PlatformPlan; it need not be a different plan.
- RENEW and CHANGE_PLAN create future terms with planned StartsAt equal to the
  current term's EndsAt. Verified payment alone does not replace current entitlements.
  Scheduled activation requires payment and `StartsAt <= now < EndsAt`.
- Operation is **not** UPGRADE/DOWNGRADE classification. Neither higher nor lower
  price determines it. The same target version can be selected through different
  permitted operations; tests use equal prices to avoid price-based inference.
- Terms are retained, not deleted. Late transitions preserve planned dates; an
  entirely missed future term expires rather than activating with shifted dates.

### Cancellation and effective time

- An ACTIVE END_OF_TERM cancellation leaves Status=ACTIVE and sets
  CancelAtPeriodEnd=true. It remains current until exclusive EndsAt; operational
  access also requires the Tenant to be ACTIVE. Before EndsAt, CancelledAt is null.
- When transition runs at or after EndsAt, explicit cancellation yields CANCELLED;
  a term without explicit cancellation yields EXPIRED. Both can have AutoRenew=false.
  Persisting CANCELLED before EndsAt would not preserve this current behavior.
- Pending cancellation is immediate: CANCELLED, CancelAtPeriodEnd=false,
  CancelledAt=cancellation processing time. A paid pending cancellation preserves
  its invoice reference and period but cannot subsequently activate.
- ACTIVE end-of-term cancellation sets CancelledAt=planned EndsAt, even when the
  worker runs late. UpdatedAt then records the later processing time; it is not a replacement.
- Reason is required and limited to 2,000 characters. Valid idempotent cancellation
  retries do not overwrite the original reason or cancellation time. Existing input
  validation still applies to retries. Historical subscription APIs return saved values.
- Cancellation here does not implement refunds, invoice voiding or payment reasons.
- Current worker skips CLOSED tenants. Closing does not rewrite subscription status:
  a paid future term stays pending and a scheduled-cancel ACTIVE term can remain
  persisted ACTIVE past EndsAt. Neither makes the CLOSED tenant operational.
  This is characterization, not a newly approved close/settlement policy.

## Future paid term

Current invariant for future RENEW / CHANGE_PLAN:

| State | Status | BillingInvoiceId | Computed PaymentVerified |
|---|---|---|---|
| No verified payment | PENDING_PAYMENT | null | false |
| Verified payment, waiting for effective time | PENDING_PAYMENT | non-null | true |
| Effective-time activation processed | ACTIVE | non-null | true |

`PaymentVerified = BillingInvoiceId.HasValue`. The invoice reference is assigned
through the trusted verified-payment path in the current implementation. This is
not a general claim that any invoice reference proves payment in other systems.
Status alone does not distinguish unpaid from paid-but-not-effective.

**This is the current PlatformTenant implementation invariant.
Canonical SRS/Database Design approval of this representation is still required.**

No PAID_PENDING_EFFECTIVE status is added. Payment does not activate the future term
early or change effective entitlements. At transition, the old natural term becomes
EXPIRED and the eligible future term becomes ACTIVE. A delayed/disabled worker can
leave no current term temporarily; reads do not implicitly activate subscriptions.

## Outbox extension

The approved Database Design currently does not list **NextAttemptAt**. It currently
provides both a durable retry schedule and a transient/terminal discriminator.
It is internal persistence state, not a FE response field or subscription source-of-truth.
Architecture approval remains pending.

| Transition/state | Status | RetryCount | NextAttemptAt | Other state |
|---|---|---|---|---|
| New | PENDING | 0 | null | Not published |
| Transient failure | FAILED | incremented | failedAt + boundedBackoff | Safe LastError retained |
| Terminal business failure | FAILED | incremented | null | Safe LastError retained; no automatic retry |
| Success / AlreadyApplied | PUBLISHED | retained | null | PublishedAt=success time; LastError cleared |

- FAILED/non-null means transient classification, **not unconditional eligibility**:
  it must also be due and below the configured retry limit.
- FAILED/null is terminal/no-retry. Increasing the retry limit must not make it eligible.
  Repository selection does not parse LastError text as a discriminator.
- ROLE_ALREADY_ASSIGNED is a terminal business rejection. Success/AlreadyApplied is
  published. Unknown rejections/unclassified failures fail closed under existing behavior.
- Retry delay is `min(base * 2^min(previousRetryCount, 20), maxDelay)`, based on the
  failure processing time, not event creation time. Defaults: base 5s, cap 900s, limit 8.
- RetryCount >= configured limit prevents selection. Exhausted transient rows remain
  FAILED with timestamp/error/history intact; they are neither deleted nor published.
  Raising the configured limit can make them eligible once due, unlike terminal rows.
- Fresh DI scope/DbContext tests establish that selection depends on persisted state,
  not an in-memory timer or classifier. They are restart-like tests, not actual process
  restarts or PostgreSQL multi-instance/exclusive-claim verification.
- The current dispatcher selects only IAM Prepare/Activate messages. Billing and
  unknown event types remain outside that dispatcher; this note adds no transport.

Removing NextAttemptAt loses both retry timing and terminal classification. Deriving
delay from OccurredAt is not equivalent when an attempt is late. In-memory timers
lose state across restart/instances; polling plus RetryCount does not provide the
same backoff. Retaining the field is a candidate decision, not an automatic approval.

## Required architecture decision

Two alternatives require explicit team approval:

**A. Approve schema extensions and update central Database Design.** Review each
field and the paid-future representation, then synchronize the canonical documentation.
This note does **not** claim A has been approved and does not edit the central document.

**B. Redesign the canonical model with equivalent durable representation, then migrate safely.**
Prove that cancellation intent, historical/API values, initial/future classification,
payment readiness, durable backoff and terminal exclusion remain representable.
Before any later migration, inventory scheduled cancellations, future paid terms,
historical metadata and PENDING/FAILED Outbox records; define compatibility, data
preservation and rollback plans. No migration is authorized or created by 4B.

Neither alternative may hide subscription state in TenantSetting, undocumented JSON,
Outbox payloads or logs, or query another service's database as a workaround.

## Characterization evidence and limits

- SubscriptionLifecycleTests: AutoRenew=false paired cancellation/expiry and initial-worker separation.
- SubscriptionApiTests: INITIAL/RENEW/CHANGE_PLAN persistence/API/invoice roundtrips;
  same-plan newer version via renew and change-plan; paid future readiness and effective entitlements.
- SubscriptionSchemaCharacterizationTests: paired expiry/cancellation with fresh DB/API reads,
  reason idempotency/length boundary, pending cancellation, late worker timestamps and CLOSED tenant edges.
- OutboxPersistenceCharacterizationTests: failure-time-based durable schedule, fresh-scope
  terminal exclusion with raised limit, and exhausted-transient eligibility with raised limit.
- ContractAuditTests: runtime and checked-in OpenAPI preserve subscription fields and
  operation enum, and do not expose NextAttemptAt. PaymentVerified semantics are tested via API roundtrips.

Integration characterization uses the service's SQLite test fixture. Passing it does
not establish PostgreSQL migration safety, actual process-restart recovery or concurrent-worker behavior.
