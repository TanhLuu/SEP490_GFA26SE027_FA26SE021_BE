# Answer style validation — 18 November 2026

## Behavior

The saved Super Admin answer style now reaches document synthesis on both the
direct-lookup and batch-reading paths. Each style has its own versioned prompt,
JSON section limit and matching validator/repair limit:

| Policy | Intended presentation | Maximum paragraphs |
| --- | --- | --- |
| CONCISE | Direct answer, prioritizing the key facts | 2 |
| STANDARD | Complete answer with relevant supporting points | 4 |
| DETAILED | Explain supported aspects, conditions and caveats separately | 6 |

These are maximum limits, not a required paragraph count. A single fact can
still be answered in one sentence. Styles do not authorize outside facts or
require padding the answer. Server and model output budgets remain enforced.
Context fitting includes the actual style instructions before selecting evidence.

Answer cache revision changed so new requests cannot reuse pre-fix cached
answers. Cache identity also retains the saved policy and answer style. Existing
conversation messages and idempotent replays are not rewritten.

## Validation

- AI unit suite: **244 passed** after final prompt changes.
- After adding a cache regression, all **38** tests in answer-style, reading
  latency and usage-policy modules passed. This includes the added test for
  separation of styles and rejection of pre-fix cache identities.
- Tests verify actual workflow prompt/schema/validator propagation on direct
  and batch paths, style caps, repair instructions, context fitting, output
  budget caps and rejection of unsupported numbers/emails/source indices.
- Actual Ollama Qwen 2.5 3B through LangChain, with identical synthetic Vietnamese
  evidence and question: CONCISE **258 characters / 1 paragraph**, STANDARD
  **616 / 3**, DETAILED **829 / 3**. All three passed the source/answer validator
  and produced citations from the original evidence. Retrieval and database
  authorization were test doubles in this comparison; these lengths are sample
  results, not guarantees for all questions.
- After reloading only the AI service, a separate demo conversation through the
  real Gateway returned a successful source-cited answer in **19.53 seconds**.
  Citations were within the selected document. No message was sent into the
  user's phone conversation and no SA policy setting was changed for testing.
- All **11** local application health endpoints returned HTTP 200.

No public DTO, frontend or APK change is needed. Web and mobile use the updated
server behavior on subsequent questions. Existing unrelated reading-progress
changes were preserved.
