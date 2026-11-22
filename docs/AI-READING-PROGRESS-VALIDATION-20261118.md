# Reading progress and latency validation — 18 November 2026

## Changes

- Reading calls now supply a full JSON schema: at most two passages, bounded
  source indices and quote length, required fields and no extra properties.
  The validator still requires quotes to occur in the original source.
- An `ANSWER` lookup skips extraction calls only when every retrieved candidate
  fits the final model context, character budget and citation limit. It retains
  the existing source recheck and answer/citation validator. Summaries,
  explanations, comparisons and larger inputs keep bounded batch reading.
- Each reading batch has a configurable 30-second deadline, including queueing.
  Timeout cancels the active execution and returns `AI_PROVIDER_TIMEOUT`;
  user cancellation is not converted to fallback evidence or timeout.
- Retrieval candidate truncation is reported as partial coverage, including
  ordinary lookups. `readCalls=0` is valid for direct synthesis.
- Mobile presents searching, checking sources and synthesizing states instead
  of `0/3`, which counted completed reading batches rather than documents.
  Confirmed provider timeouts clear the waiting state and can be retried with
  a new attempt ID while retaining the visible user message.

## Automated validation

- AI unit suite: **224 passed** (`pytest tests --ignore=tests/integration -q
  -p no:cacheprovider`). Includes access revocation, original quote preservation,
  direct vs batch routing, partial coverage, timeout and cancellation.
- The initial unfiltered pytest invocation also collected database integration
  tests. Six setup guards refused to run without their dedicated isolated test
  cluster. Those integration cases are not claimed as passed; no live database
  was substituted for the required test cluster.
- Mobile full suite: **267 passed**. After adding the provider-timeout retry
  regression case, all **9** tests in `assistant_regression_test.dart` passed.
- `flutter analyze`: **No issues found**. Changed Dart files formatted and both
  repository diffs checked for whitespace errors.
- Gateway SSE smoke: an isolated demo lookup delivered live reading progress at
  approximately 24.56 s (0/3), 28.56 s (1/3), 33.47 s (2/3), 38.23 s (3/3),
  then a source-cited answer at 39.75 s. All citations belonged to the selected
  document. Planning and retrieval account for the time before reading begins.
- A second Gateway smoke asking for a summary reached synthesis after 18.72 s,
  then failed answer validation with `AI_ASSISTANT_INVALID_RESPONSE`. The log
  recorded `NUMBER_NOT_IN_EVIDENCE`. This check remains enforced; the change
  does not claim to fix every model answer or summary.
- Separate real Ollama/LangChain checks with public synthetic Vietnamese source
  text passed both direct lookup (one synthesis call, 7.31 s) and summary
  (one reading call plus synthesis, 2.77 s). Database retrieval/access checks
  were test doubles in these two checks; they are not end-to-end authorization
  tests or general latency guarantees.
- All 11 local service health checks returned HTTP 200 after reloading AI.
  Both application models continued to report 100% GPU placement.

## Mobile build and installation

- Debug APK built with the existing Flutter SDK and
  `API_GATEWAY_URL=http://127.0.0.1:5001`.
- Installed using `adb install -r` on the connected Xiaomi; application data
  preserved, USB forwarding for port 5001 restored, MainActivity launched.
- Installed APK and local build SHA-256 matched:
  `14714f4b95e9c7186609e21034a5cad5aaff91cd1bad5165b8447d63599bd32d`.
- The installed Flutter SDK requires four updated transitive lockfile entries:
  matcher, meta, test_api and vector_math. No application dependency was added.
- No new question was sent into the user's phone conversation. Visible pending
  states were exercised by widget tests; Gateway checks used separate demo
  conversations. Conversational answer accuracy still needs user acceptance.
