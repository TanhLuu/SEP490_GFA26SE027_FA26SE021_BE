# PlatformTenant: reduced unit-test suite

## Per-FN cap (2026-11-03, second reduction)

The suite was cut to **at most 6 cases per FN** to match the density of the other rewritten services. Per FN the selection keeps the first A and first B case, then takes cases round-robin across that FN's test files (N first). Test files left without cases were deleted; shared fixtures were not changed.

| Measure | Before | After |
| --- | ---: | ---: |
| Facts / UnitCases | 374 | **174/174 passed** |
| Test files with cases | | 100 |

UTCIDs were renumbered contiguously within each FN (attribute and method name). [case-id-changes.csv](case-id-changes.csv) maps every previous case to its new id or marks it removed; [test-cases.csv](test-cases.csv) lists the current cases. Current run: [TRX](Evidence/platform-capped.trx).

Every mutation listed under *Mutation proof* below still has at least one killing test in the reduced suite; tests needed for that were kept within the cap. Sections below this one describe the previous state; their case counts, UTCIDs and evidence files refer to that state.

| FN | Before | After |
| --- | ---: | ---: |
| FN-011-01 | 4 | 4 |
| FN-011-02 | 4 | 4 |
| FN-012-01 | 4 | 4 |
| FN-012-02 | 4 | 4 |
| FN-012-03 | 30 | 6 |
| FN-012-04 | 16 | 6 |
| FN-012-05 | 18 | 6 |
| FN-013-01 | 11 | 6 |
| FN-013-02 | 6 | 6 |
| FN-013-03 | 5 | 5 |
| FN-014-01 | 37 | 6 |
| FN-014-02 | 22 | 6 |
| FN-014-03 | 6 | 6 |
| FN-014-04 | 11 | 6 |
| FN-014-05 | 7 | 6 |
| FN-015-01 | 16 | 6 |
| FN-015-02 | 6 | 6 |
| FN-015-03 | 18 | 6 |
| FN-016-01 | 10 | 6 |
| FN-016-02 | 6 | 6 |
| FN-016-03 | 14 | 6 |
| FN-016-04 | 5 | 5 |
| FN-017-01 | 10 | 6 |
| FN-017-02 | 8 | 6 |
| FN-017-03 | 24 | 6 |
| FN-017-04 | 7 | 6 |
| FN-018-01 | 7 | 6 |
| FN-018-02 | 19 | 6 |
| FN-018-03 | 26 | 6 |
| FN-018-04 | 2 | 2 |
| FN-018-05 | 2 | 2 |
| FN-018-06 | 9 | 6 |

Updated 2026-11-03 on `feature/capstone-completion`. Permanent edits are confined to this UnitTests project. No commit, bulk staging, source refactor, FE/API contract change, integration-test edit, shared-test edit or csproj edit.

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
