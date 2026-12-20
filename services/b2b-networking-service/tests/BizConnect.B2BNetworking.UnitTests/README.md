# B2B Networking · Unit Test

## Scope

Run from this project directory. The project exercises 39 handlers in
`Application/Features` through their real `Handle` implementations, with deterministic clocks and
in-memory fakes. It references only Domain and Application; PostgreSQL constraints and service
communication belong to the separate integration tests.

Covered areas:

- Connections and business introductions: request, accept, decline, withdraw, block, unblock, close,
  connection context validation and eligibility checks.
- Meetings: create, reschedule, accept, cancel and complete, including participant authorization,
  allowance reservation/refund and future-meeting cancellation.
- Business needs: create, update, activate, pause, close, delete, change expiry, owner read and
  association-scoped search.
- Messaging and business cards: open conversation, send message, clear
  history, messages and attachment access, personal card and QR resolution.
- Matching and recommendations: generate and explain recommendations, stored recommendation reads,
  dismiss/restore, refresh, sweep, and basic/AI ranking fallbacks.

Handlers that only project read models, expose directory/insight listings, serve generic paging or
counting, or merely forward infrastructure calls were removed rather than excluded through filters.

## Run

```bash
dotnet test -c Release -p:NuGetAudit=false
```

All 153 tests run by default. Type N covers normal inputs, A covers abnormal cases and B covers boundary values.

```bash
dotnet test -c Release -p:NuGetAudit=false --filter "Scope=Core"
```

## Adding tests

Mirror the handler path under `Features/`. Put one `*HandlerTests` class per handler, call the real
`Handle` directly (or through a small helper), seed prior state in the fakes, and assert the specific
result, error code and side effects. Do not call another handler to arrange a test, and do not assert
only on fake bookkeeping. Cover normal, negative and meaningful boundary cases. Keep comments and
class summaries in English and mark each test class with `Scope=Core`.
