# PlatformTenant: reduced unit-test suite

## 70 test cases per KLOC (2026-11-03)

The suite now holds **248 cases (248/248 passed)**, sized so each FN reaches the Report 5 norm of 70 test cases per KLOC: the target per FN is ceil(LOC x 70 / 1000). Cases came from the original suite (374 cases) first, keeping the mutation killers listed under *Mutation proof*; the remainder were written new with the same hand-written fakes.

| Measure | Original | Now |
| --- | ---: | ---: |
| Facts / UnitCases | 374 | **248/248 passed** |
| Test files with cases | | 120 |

UTCIDs are contiguous within each FN (attribute and method name). [case-id-changes.csv](case-id-changes.csv) maps every original case to its current id or marks it removed; [test-cases.csv](test-cases.csv) lists the current cases. Current run: [TRX](Evidence/platform-70kloc.trx).

Sections below this one describe earlier states; their counts, UTCIDs and evidence files refer to those states.

| FN | LOC | Target (LOC x 70 / 1000) | Cases |
| --- | ---: | ---: | ---: |
| FN-011-01 | 125 | 9 | 9 |
| FN-011-02 | 42 | 3 | 4 |
| FN-012-01 | 48 | 4 | 4 |
| FN-012-02 | 38 | 3 | 4 |
| FN-012-03 | 190 | 14 | 14 |
| FN-012-04 | 164 | 12 | 12 |
| FN-012-05 | 184 | 13 | 13 |
| FN-013-01 | 99 | 7 | 7 |
| FN-013-02 | 169 | 12 | 12 |
| FN-013-03 | 148 | 11 | 11 |
| FN-014-01 | 153 | 11 | 11 |
| FN-014-02 | 115 | 9 | 9 |
| FN-014-03 | 47 | 4 | 4 |
| FN-014-04 | 65 | 5 | 5 |
| FN-014-05 | 119 | 9 | 9 |
| FN-015-01 | 104 | 8 | 8 |
| FN-015-02 | 256 | 18 | 18 |
| FN-015-03 | 99 | 7 | 7 |
| FN-016-01 | 156 | 11 | 11 |
| FN-016-02 | 69 | 5 | 5 |
| FN-016-03 | 189 | 14 | 14 |
| FN-016-04 | 33 | 3 | 4 |
| FN-017-01 | 19 | 2 | 4 |
| FN-017-02 | 20 | 2 | 4 |
| FN-017-03 | 105 | 8 | 8 |
| FN-017-04 | 5 | 1 | 4 |
| FN-018-01 | 45 | 4 | 4 |
| FN-018-02 | 44 | 4 | 4 |
| FN-018-03 | 73 | 6 | 6 |
| FN-018-04 | 72 | 6 | 6 |
| FN-018-05 | 70 | 5 | 5 |
| FN-018-06 | 110 | 8 | 8 |

## Verified result

| Measure | Before reduction | Current |
| --- | ---: | ---: |
| Facts / UnitCases | 395 | **374/374 passed** |
| Handler use cases | 148 | **148/148 retained with a normal case** |
| Failed / skipped | 0 / 0 | **0 / 0** |

Release build passed. Final build/test logs are linked below. Existing warnings in production/shared projects are outside this tests-only change; no production source was permanently changed.

Removed **190 unused fixture members**, extracted/consolidated **6 small per-test fixtures**, and removed **651 semantically unused using directives**. The using cleanup was checked with Roslyn against the actual project references and linked UnitCase source, with zero compilation errors. Shared fixtures are constructed afresh in each test instance; no mutable state is shared between Facts. Handlers are still explicitly constructed with handwritten fakes and called directly.

Thirteen identical non-administrator cases moved from thin AI wrapper handlers into the shared AiAdministrationActions guard. Two explicit cases now prove unauthenticated and non-Super-Admin denial; each wrapper still tests its operation and arguments. The authoritative tenant-usage test also proves forwarding. Nine success/replay pairs became coherent lifecycle cases, retaining their state, invoice, outbox and version assertions. M06 and M07 specifically prove the centralized guard and merged replay tests still catch faults.

## Simple style update

The current tests follow the Notification/Billing style: named action helpers, fresh per-test `World` objects, short arrange/act/assert blocks and one statement per line. Repeated Company Membership exception checks use `Expect.Failure`; repeated Community Event setup uses explicit `SeedEvent`, `SeedArticle`, `SeedSurvey` and `SeedRegistration` helpers. Handlers remain directly constructed; no mediator or reflective dispatch was added.

**374/374 passed** after this readability refactor. All FN/UTCID/method names and metadata values are unchanged; source, integration tests and csproj hashes match the start of this update. See [current TRX](Evidence/platform-simple.trx), [current test log](Evidence/simple-style-test.log) and [style audit](Evidence/simple-style-audit.json). Mutation evidence below belongs to the preceding reduced suite; this update changes test organization/readability and does not claim another mutation run.

## Counts by function

| FN | Before reduction | Current |
| --- | ---: | ---: |
| FN-011-01 | 4 | 4 |
| FN-011-02 | 4 | 4 |
| FN-012-01 | 5 | 4 |
| FN-012-02 | 5 | 4 |
| FN-012-03 | 32 | 30 |
| FN-012-04 | 16 | 16 |
| FN-012-05 | 18 | 18 |
| FN-013-01 | 11 | 11 |
| FN-013-02 | 7 | 6 |
| FN-013-03 | 7 | 5 |
| FN-014-01 | 37 | 37 |
| FN-014-02 | 22 | 22 |
| FN-014-03 | 6 | 6 |
| FN-014-04 | 11 | 11 |
| FN-014-05 | 7 | 7 |
| FN-015-01 | 16 | 16 |
| FN-015-02 | 6 | 6 |
| FN-015-03 | 18 | 18 |
| FN-016-01 | 10 | 10 |
| FN-016-02 | 6 | 6 |
| FN-016-03 | 14 | 14 |
| FN-016-04 | 6 | 5 |
| FN-017-01 | 10 | 10 |
| FN-017-02 | 8 | 8 |
| FN-017-03 | 36 | 24 |
| FN-017-04 | 7 | 7 |
| FN-018-01 | 7 | 7 |
| FN-018-02 | 19 | 19 |
| FN-018-03 | 26 | 26 |
| FN-018-04 | 2 | 2 |
| FN-018-05 | 2 | 2 |
| FN-018-06 | 10 | 9 |
| **Total** | **395** | **374** |

No new FN code was introduced during reduction. Codes introduced in the earlier complete rewrite remain:

- FN-017-03: Manage AI providers, models, usage policy and statistics.
- FN-017-04: Synchronize AI entitlement snapshots.
- FN-016-04: Synchronize cancelled subscription invoices.
- FN-018-06: Deliver support and lifecycle notifications.

[use-cases.csv](use-cases.csv) maps all handlers. [test-cases.csv](test-cases.csv) gives the current FN/UTCID/method mapping. **UTCIDs were renumbered contiguously within each FN**; [case-id-changes.csv](case-id-changes.csv) maps every one of the previous 395 cases to its current method, including merged/shared checks. Report 5 must use these current mappings rather than old TRX IDs.

## Consolidated scenarios

| File | Previous case | Current scenario |
| --- | --- | --- |
| GetAiModelsTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| GetAiProvidersTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| GetAiStatisticsTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| GetAiUsagePolicyTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| GetAvailableAiModelsTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| GetTenantAiUsageTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| DeleteAiModelTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| DeleteAiProviderTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| TestAiModelConnectionTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| TestAiProviderConnectionTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| UpdateAiModelTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| UpdateAiProviderTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| UpdateAiUsagePolicyTests.cs | `RejectsNonAdministrator` | `AiAdministrationActionsTests.RejectsNonAdministrator` |
| CreateManagedTenantTests.cs | `ReplayDoesNotCreateAnotherAssociation` | `CreatesOnePendingTenantAcrossReplay` |
| SelectInitialSubscriptionPlanTests.cs | `SameSelectionIsIdempotent` | `SelectsInitialPlanAndReplaysWithoutSecondInvoice` |
| SubscriptionInvoiceSynchronizationTests.cs | `ReplayDoesNotAdvanceTermAgain` | `VoidedInvoiceCancelsUnpaidTermIdempotently` |
| DispatchSupportNoticeTests.cs | `PublishedEventIsNotSentAgain` | `PublishesSupportUpdateAndAcknowledgesOnlyOnce` |
| StartTenantClosingTests.cs | `ReplayDoesNotEmitAnotherEvent` | `AppliesLifecycleAndEmitsAccessEventOnlyOnce` |
| CloseTenantTests.cs | `ReplayDoesNotEmitAnotherEvent` | `AppliesLifecycleAndEmitsAccessEventOnlyOnce` |
| ReactivateTenantTests.cs | `ReplayDoesNotEmitAnotherEvent` | `AppliesLifecycleAndEmitsAccessEventOnlyOnce` |
| CompleteTenantProvisioningTests.cs | `ReplayDoesNotDuplicateAccessEvent` | `ActivatesPreparedTenantAndReplaysWithoutSecondEvent` |
| ProcessVerifiedPaymentTests.cs | `ReplayOfSameEventIsIdempotent` | `RecordsVerifiedInvoiceAndDeduplicatesReplay` |
| GetTenantAiUsageTests.cs | `ForwardsAuthorizedRequest` | `UsesAuthoritativeChatUsage` |

## Mutation proof on the reduced suite

Each source fault was introduced separately, detected by the entire current suite, and restored byte-for-byte. The final restored-source run is 374/374.

| ID | Deliberate fault | Example failing test | Failed / total |
| --- | --- | --- | ---: |
| M01 | Support reply ignores stale version | `FN018_02_UTCID18_StaleVersionIsRejectedBeforeMutation` | 1/374 |
| M02 | Renewal permits another pending purchase | `FN016_02_UTCID05_ExistingPendingPurchaseBlocksDuplicateInvoice` | 1/374 |
| M03 | Description update ignores stale timestamp | `FN014_01_UTCID21_RejectsStaleProfile` | 1/374 |
| M04 | Chat grants access without question allowance | `FN017_04_UTCID02_MissingQuestionAllowanceCannotGrantChat` | 1/374 |
| M05 | Initial plan does not require legal approval | `FN012_02_UTCID03_UnapprovedLegalDossierBlocksPurchase` | 1/374 |
| M06 | Shared AI authorization is bypassed | `FN017_03_UTCID06_RejectsUnauthenticatedAccount` | 2/374 |
| M07 | Lifecycle replay emits duplicate access events | `FN013_02_UTCID05_AppliesLifecycleAndEmitsAccessEventOnlyOnce` | 3/374 |

SHA-256 verified **872 protected source, integration and project files unchanged** against the start of this reduction. Each mutation also has an exact restoration hash. FN/UTCID pairs remain unique and contiguous; all Facts have metadata; no Theory, InlineData, skip, mock library or reflection-based handler construction was added.

## Evidence and limits

See [final TRX](Evidence/platform-final.trx), [build](Evidence/build-final.log), [test](Evidence/test-final.log), [mutation results](Evidence/mutation-results.json), [metadata audit](Evidence/metadata-audit.json), and [source integrity](Evidence/source-integrity.json). M01 through M07 logs/TRX contain deliberate failing runs as mutation evidence.

These are unit results. They do not establish PostgreSQL transaction behavior, real external-service integration, performance under load or a percentage of code coverage. Reducing test maintenance does not change the running application's performance.

```powershell
dotnet test services/platform-tenant-service/tests/BizConnect.PlatformTenant.UnitTests/BizConnect.PlatformTenant.UnitTests.csproj -c Release
```

Execution used isolated artifacts at `E:/Project/SEP490/outputs/unit-rewrite-20261103/artifacts`. Reproducible run logs for this reduction are at `E:/Project/SEP490/outputs/unit-reduction-20261103/platform-tenant`.
