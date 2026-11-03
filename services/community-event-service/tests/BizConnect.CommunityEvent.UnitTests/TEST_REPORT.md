# CommunityEvent: reduced unit-test suite

## Per-FN cap (2026-11-03, second reduction)

The suite was cut to **at most 6 cases per FN** to match the density of the other rewritten services. Per FN the selection keeps the first A and first B case, then takes cases round-robin across that FN's test files (N first). Test files left without cases were deleted; shared fixtures were not changed.

| Measure | Before | After |
| --- | ---: | ---: |
| Facts / UnitCases | 217 | **132/132 passed** |
| Test files with cases | | 84 |

UTCIDs were renumbered contiguously within each FN (attribute and method name). [case-id-changes.csv](case-id-changes.csv) maps every previous case to its new id or marks it removed; [test-cases.csv](test-cases.csv) lists the current cases. Current run: [TRX](Evidence/community-capped.trx).

Every mutation listed under *Mutation proof* below still has at least one killing test in the reduced suite; tests needed for that were kept within the cap. Sections below this one describe the previous state; their case counts, UTCIDs and evidence files refer to that state.

| FN | Before | After |
| --- | ---: | ---: |
| FN-043-01 | 15 | 6 |
| FN-043-02 | 6 | 6 |
| FN-043-03 | 3 | 3 |
| FN-043-04 | 10 | 6 |
| FN-044-01 | 15 | 6 |
| FN-044-02 | 9 | 6 |
| FN-045-01 | 5 | 5 |
| FN-045-02 | 7 | 6 |
| FN-045-03 | 12 | 6 |
| FN-045-04 | 4 | 4 |
| FN-046-01 | 13 | 6 |
| FN-046-02 | 13 | 6 |
| FN-046-03 | 3 | 3 |
| FN-046-04 | 5 | 5 |
| FN-047-01 | 10 | 6 |
| FN-047-02 | 7 | 6 |
| FN-047-03 | 6 | 6 |
| FN-048-01 | 16 | 6 |
| FN-048-02 | 3 | 3 |
| FN-048-03 | 3 | 3 |
| FN-048-04 | 20 | 6 |
| FN-049-01 | 4 | 4 |
| FN-049-02 | 10 | 6 |
| FN-049-03 | 6 | 6 |
| FN-049-04 | 12 | 6 |

Updated 2026-11-03 on `feature/capstone-completion`. Permanent edits are confined to this UnitTests project. No commit, bulk staging, source refactor, FE/API contract change, integration-test edit, shared-test edit or csproj edit.

## Verified result

| Measure | Before reduction | Current |
| --- | ---: | ---: |
| Facts / UnitCases | 217 | **217/217 passed** |
| Handler use cases | 94 | **94/94 retained with a normal case** |
| Failed / skipped | 0 / 0 | **0 / 0** |

Release build passed. Final build/test logs are linked below. Existing warnings in production/shared projects are outside this tests-only change; no production source was permanently changed.

Removed **206 unused fixture members**, extracted/consolidated **1 small per-test fixtures**, and removed **515 semantically unused using directives**. The using cleanup was checked with Roslyn against the actual project references and linked UnitCase source, with zero compilation errors. Shared fixtures are constructed afresh in each test instance; no mutable state is shared between Facts. Handlers are still explicitly constructed with handwritten fakes and called directly.

All 217 existing cases remain because they check distinct rules or mandatory handler entry points. Reduction is in unused setup members, duplicate event fixture fields and using directives. The suite retains all article visibility/version, event billing, anonymous survey, voting snapshot/quorum, QR expiry and offline replay checks. The existing 35 production ISender dependencies remain: tests call Handle directly and provide a capture/outcome stub without starting MediatR; src is outside scope.

## Simple style update

The current tests follow the Notification/Billing style: named action helpers, fresh per-test `World` objects, short arrange/act/assert blocks and one statement per line. Repeated Company Membership exception checks use `Expect.Failure`; repeated Community Event setup uses explicit `SeedEvent`, `SeedArticle`, `SeedSurvey` and `SeedRegistration` helpers. Handlers remain directly constructed; no mediator or reflective dispatch was added.

**217/217 passed** after this readability refactor. All FN/UTCID/method names and metadata values are unchanged; source, integration tests and csproj hashes match the start of this update. See [current TRX](Evidence/community-simple.trx), [current test log](Evidence/simple-style-test.log) and [style audit](Evidence/simple-style-audit.json). Mutation evidence below belongs to the preceding reduced suite; this update changes test organization/readability and does not claim another mutation run.

## Counts by function

| FN | Before reduction | Current |
| --- | ---: | ---: |
| FN-043-01 | 15 | 15 |
| FN-043-02 | 6 | 6 |
| FN-043-03 | 3 | 3 |
| FN-043-04 | 10 | 10 |
| FN-044-01 | 15 | 15 |
| FN-044-02 | 9 | 9 |
| FN-045-01 | 5 | 5 |
| FN-045-02 | 7 | 7 |
| FN-045-03 | 12 | 12 |
| FN-045-04 | 4 | 4 |
| FN-046-01 | 13 | 13 |
| FN-046-02 | 13 | 13 |
| FN-046-03 | 3 | 3 |
| FN-046-04 | 5 | 5 |
| FN-047-01 | 10 | 10 |
| FN-047-02 | 7 | 7 |
| FN-047-03 | 6 | 6 |
| FN-048-01 | 16 | 16 |
| FN-048-02 | 3 | 3 |
| FN-048-03 | 3 | 3 |
| FN-048-04 | 20 | 20 |
| FN-049-01 | 4 | 4 |
| FN-049-02 | 10 | 10 |
| FN-049-03 | 6 | 6 |
| FN-049-04 | 12 | 12 |
| **Total** | **217** | **217** |

No new FN code was introduced during reduction. Codes introduced in the earlier complete rewrite remain:

- FN-048-04: Apply trusted event fee billing outcomes.
- FN-043-04: Deliver community announcements and lifecycle notices.
- FN-049-04: Maintain lifecycle and read engagement evidence.

[use-cases.csv](use-cases.csv) maps all handlers. [test-cases.csv](test-cases.csv) gives the current FN/UTCID/method mapping. **UTCIDs were renumbered contiguously within each FN**; [case-id-changes.csv](case-id-changes.csv) maps every one of the previous 217 cases to its current method, including merged/shared checks. Report 5 must use these current mappings rather than old TRX IDs.

## Consolidated scenarios

No Fact was removed from this service; setup code was reduced.

## Mutation proof on the reduced suite

Each source fault was introduced separately, detected by the entire current suite, and restored byte-for-byte. The final restored-source run is 217/217.

| ID | Deliberate fault | Example failing test | Failed / total |
| --- | --- | --- | ---: |
| M01 | Accept stale article versions | `FN043_02_UTCID04_RejectsStaleVersion` | 4/217 |
| M02 | Allow creating an event at the exhausted monthly quota | `FN047_01_UTCID06_RejectsAtQuotaBoundary` | 1/217 |
| M03 | Ignore atomic duplicate-vote rejection | `FN046_02_UTCID03_RejectsSecondVote` | 1/217 |
| M04 | Leak respondent identity in anonymous survey | `FN045_03_UTCID01_SubmitsAnonymousResponseOncePerCompany` | 1/217 |
| M05 | Accept an expired venue QR window | `FN049_01_UTCID03_ExpiresAfterTwoWindows` | 1/217 |

SHA-256 verified **448 protected source, integration and project files unchanged** against the start of this reduction. Each mutation also has an exact restoration hash. FN/UTCID pairs remain unique and contiguous; all Facts have metadata; no Theory, InlineData, skip, mock library or reflection-based handler construction was added.

## Evidence and limits

See [final TRX](Evidence/community-final.trx), [build](Evidence/build-final.log), [test](Evidence/test-final.log), [mutation results](Evidence/mutation-results.json), [metadata audit](Evidence/metadata-audit.json), and [source integrity](Evidence/source-integrity.json). M01 through M05 logs/TRX contain deliberate failing runs as mutation evidence.

These are unit results. They do not establish PostgreSQL transaction behavior, real external-service integration, performance under load or a percentage of code coverage. Reducing test maintenance does not change the running application's performance.

```powershell
dotnet test services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests/BizConnect.CommunityEvent.UnitTests.csproj -c Release
```

Execution used isolated artifacts at `E:/Project/SEP490/outputs/unit-rewrite-20261103/artifacts`. Reproducible run logs for this reduction are at `E:/Project/SEP490/outputs/unit-reduction-20261103/community-event`.
