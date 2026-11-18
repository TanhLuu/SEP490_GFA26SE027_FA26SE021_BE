# Context and intent resolution — 19 November 2026

## Problem observed

Recent real messages containing “Thông tin” ran the correct concise/detailed
synthesis prompts, but both produced almost the same unrelated restaurant and
BizConnect information. Execution records showed invalid semantic planning,
followed by a fallback that searched the original vague message. Presentation
settings could not repair the missing intent or unsuitable source selection.

## Behavior after the change

- A small structured scope decision uses current and prior USER requests and
  the pending clarification. It does not receive retrieved topics, catalog
  titles or old assistant factual prose as the source of an intent.
- Unresolved intent leads directly to a server-owned clarification and optional
  authorized document titles. Actual account/service questions receive the
  document-only scope reply. Neither path performs a document content search.
- For a document request, a separate bounded operation decision distinguishes
  factual lookup, explanation, comparison and summary. The query planner only
  resolves a standalone question and allowed catalog indices. This avoids
  asking the small local model to classify all modes and construct all optional
  fields in one large output.
- All decisions use strict schemas and validators. A failed/metadata-only plan
  cannot fall back to guessing a topic or searching arbitrary user text.
  Provider errors and user cancellation retain their original error behavior.
- Query provenance and source allowlists remain enforced. Exact document-title
  references in the validated query bind to the matching current catalog entry,
  correcting a model's unrelated but otherwise allowed index.
- Removed the obsolete blind-search fallback, generated clarification branch,
  and unused plain-text JSON schema/validator helpers. Language regression tests
  now exercise the active source-mapped document answer validator.
- New cache revision prevents reuse of earlier answers to unresolved requests.
  Existing messages are retained; public DTOs, mobile and web builds are unchanged.

## Validation

- **263 AI unit tests passed**, excluding the separately configured database
  integration suite. Tests cover scope/operation separation, no retrieval for
  clarification/account routes, source binding, invalid source indices and
  unsupported numbers, current catalog choices, malformed decisions, provider
  errors and cancellation. Existing language and citation guards still pass.
- **10 real Qwen 2.5 3B/LangChain semantic pipeline checks passed** with a
  synthetic four-document catalog: vague Vietnamese and English requests,
  clear lookup, explanation, all-document summary, follow-up binding to the
  correct document, unresolved history containing unrelated old cited topics,
  account-state requests, and policy questions in documents. Ordinary warm
  scope/operation/query decisions in this sample took about one second; this
  is not a general latency or universal model-accuracy guarantee.
- After reloading only the AI service, real Gateway tests in separate demo
  conversations passed:
  - “Thông tin” with all active documents: clarification, zero citations, no
    document read coverage, **5.44 s** including the first model load/prefill.
  - “Cho tôi biết thêm” after that clarification: clarification again rather
    than adopting a listed title as intent, zero citations, **0.75 s**.
  - A clear title lookup in a selected real document: successful answer with
    a citation belonging to that document, **19.33 s**.
- All **11 local health endpoints** returned HTTP 200 after the reload.

No test message was sent into the user's phone conversation, no stored chat
was rewritten, and no Super Admin policy was changed for these checks.
