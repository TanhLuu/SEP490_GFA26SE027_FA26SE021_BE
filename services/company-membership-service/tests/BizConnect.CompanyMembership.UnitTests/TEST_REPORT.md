# CompanyMembership: reduced unit-test suite

## 70 test cases per KLOC (2026-11-03)

The suite now holds **269 cases (269/269 passed)**, sized so each FN reaches the Report 5 norm of 70 test cases per KLOC: the target per FN is ceil(LOC x 70 / 1000). Cases came from the original suite (315 cases) first, keeping the mutation killers listed under *Mutation proof*; the remainder were written new with the same hand-written fakes.

| Measure | Original | Now |
| --- | ---: | ---: |
| Facts / UnitCases | 315 | **269/269 passed** |
| Test files with cases | | 130 |

UTCIDs are contiguous within each FN (attribute and method name). [case-id-changes.csv](case-id-changes.csv) maps every original case to its current id or marks it removed; [test-cases.csv](test-cases.csv) lists the current cases. Current run: [TRX](Evidence/company-70kloc.trx).

Sections below this one describe earlier states; their counts, UTCIDs and evidence files refer to those states.

| FN | LOC | Target (LOC x 70 / 1000) | Cases |
| --- | ---: | ---: | ---: |
| FN-019-01 | 65 | 5 | 5 |
| FN-019-02 | 86 | 7 | 7 |
| FN-019-03 | 86 | 7 | 7 |
| FN-019-04 | 5 | 1 | 1 |
| FN-020-01 | 43 | 4 | 4 |
| FN-020-02 | 38 | 3 | 4 |
| FN-020-03 | 72 | 6 | 6 |
| FN-021-01 | 22 | 2 | 4 |
| FN-021-02 | 47 | 4 | 4 |
| FN-022-01 | 163 | 12 | 12 |
| FN-022-02 | 71 | 5 | 5 |
| FN-022-03 | 258 | 19 | 19 |
| FN-022-04 | 319 | 23 | 23 |
| FN-023-01 | 39 | 3 | 4 |
| FN-023-02 | 49 | 4 | 4 |
| FN-024-01 | 46 | 4 | 4 |
| FN-024-02 | 38 | 3 | 3 |
| FN-025-01 | 77 | 6 | 6 |
| FN-025-02 | 69 | 5 | 5 |
| FN-026-01 | 85 | 6 | 6 |
| FN-026-02 | 30 | 3 | 4 |
| FN-027-01 | 59 | 5 | 5 |
| FN-027-02 | 13 | 1 | 2 |
| FN-028-01 | 126 | 9 | 9 |
| FN-028-02 | 22 | 2 | 4 |
| FN-028-03 | 150 | 11 | 11 |
| FN-028-04 | 137 | 10 | 10 |
| FN-028-05 | 152 | 11 | 11 |
| FN-029-01 | 62 | 5 | 5 |
| FN-029-02 | 56 | 4 | 4 |
| FN-030-01 | 13 | 1 | 4 |
| FN-030-02 | 55 | 4 | 4 |
| FN-030-03 | 58 | 5 | 5 |
| FN-030-04 | 32 | 3 | 4 |
| FN-030-05 | 46 | 4 | 4 |
| FN-030-06 | 123 | 9 | 9 |
| FN-031-01 | 76 | 6 | 6 |
| FN-031-02 | 97 | 7 | 7 |
| FN-031-03 | 165 | 12 | 12 |
| FN-031-04 | 39 | 3 | 4 |
| FN-031-05 | 27 | 2 | 4 |
| FN-031-06 | 103 | 8 | 8 |

## Verified result

| Measure | Before reduction | Current |
| --- | ---: | ---: |
| Facts / UnitCases | 321 | **315/315 passed** |
| Handler use cases | 145 | **145/145 retained with a normal case** |
| Failed / skipped | 0 / 0 | **0 / 0** |

Release build passed. Final build/test logs are linked below. Existing warnings in production/shared projects are outside this tests-only change; no production source was permanently changed.

Removed **327 unused fixture members**, extracted/consolidated **11 small per-test fixtures**, and removed **757 semantically unused using directives**. The using cleanup was checked with Roslyn against the actual project references and linked UnitCase source, with zero compilation errors. Shared fixtures are constructed afresh in each test instance; no mutable state is shared between Facts. Handlers are still explicitly constructed with handwritten fakes and called directly.

Six success/replay pairs became single lifecycle tests: industry assignment, allowance consumption, invitation creation, package purchase, invoice-issued handling and verified payment delivery. Duplicate checks, billing correlation, ownership, quota, rollback, AI compensation and processing-lease cases remain. The successful exact upload-budget case is classified N; the rejected upper-bound case remains B. M06 proves repeated allowance consumption is still detected by the merged normal case.

## Simple style update

The current tests follow the Notification/Billing style: named action helpers, fresh per-test `World` objects, short arrange/act/assert blocks and one statement per line. Repeated Company Membership exception checks use `Expect.Failure`; repeated Community Event setup uses explicit `SeedEvent`, `SeedArticle`, `SeedSurvey` and `SeedRegistration` helpers. Handlers remain directly constructed; no mediator or reflective dispatch was added.

**315/315 passed** after this readability refactor. All FN/UTCID/method names and metadata values are unchanged; source, integration tests and csproj hashes match the start of this update. See [current TRX](Evidence/company-simple.trx), [current test log](Evidence/simple-style-test.log) and [style audit](Evidence/simple-style-audit.json). Mutation evidence below belongs to the preceding reduced suite; this update changes test organization/readability and does not claim another mutation run.

## Counts by function

| FN | Before reduction | Current |
| --- | ---: | ---: |
| FN-019-01 | 18 | 18 |
| FN-019-02 | 12 | 12 |
| FN-019-03 | 2 | 2 |
| FN-019-04 | 1 | 1 |
| FN-020-01 | 9 | 9 |
| FN-020-02 | 5 | 4 |
| FN-020-03 | 10 | 10 |
| FN-021-01 | 4 | 4 |
| FN-021-02 | 4 | 4 |
| FN-022-01 | 7 | 7 |
| FN-022-02 | 3 | 3 |
| FN-022-03 | 16 | 16 |
| FN-022-04 | 11 | 11 |
| FN-023-01 | 9 | 9 |
| FN-023-02 | 2 | 2 |
| FN-024-01 | 6 | 6 |
| FN-024-02 | 3 | 3 |
| FN-025-01 | 10 | 10 |
| FN-025-02 | 8 | 8 |
| FN-026-01 | 10 | 9 |
| FN-026-02 | 6 | 6 |
| FN-027-01 | 9 | 9 |
| FN-027-02 | 2 | 2 |
| FN-028-01 | 10 | 9 |
| FN-028-02 | 4 | 4 |
| FN-028-03 | 8 | 8 |
| FN-028-04 | 20 | 19 |
| FN-028-05 | 16 | 14 |
| FN-029-01 | 7 | 7 |
| FN-029-02 | 4 | 4 |
| FN-030-01 | 9 | 9 |
| FN-030-02 | 11 | 11 |
| FN-030-03 | 6 | 6 |
| FN-030-04 | 5 | 5 |
| FN-030-05 | 3 | 3 |
| FN-030-06 | 15 | 15 |
| FN-031-01 | 5 | 5 |
| FN-031-02 | 6 | 6 |
| FN-031-03 | 6 | 6 |
| FN-031-04 | 6 | 6 |
| FN-031-05 | 4 | 4 |
| FN-031-06 | 9 | 9 |
| **Total** | **321** | **315** |

No new FN code was introduced during reduction. Codes introduced in the earlier complete rewrite remain:

- FN-019-04: Publish approved company ownership events.
- FN-028-04: Enforce membership allowances and platform quotas.
- FN-028-05: Apply verified billing and maintain membership terms.
- FN-030-05: Deliver membership lifecycle and renewal notifications.
- FN-030-06: Read community eligibility and engagement projections.
- FN-031-05: Synchronize company and membership AI context.
- FN-031-06: Ask association AI assistant and resolve requesting account.

[use-cases.csv](use-cases.csv) maps all handlers. [test-cases.csv](test-cases.csv) gives the current FN/UTCID/method mapping. **UTCIDs were renumbered contiguously within each FN**; [case-id-changes.csv](case-id-changes.csv) maps every one of the previous 321 cases to its current method, including merged/shared checks. Report 5 must use these current mappings rather than old TRX IDs.

## Consolidated scenarios

| File | Previous case | Current scenario |
| --- | --- | --- |
| AllowanceConsumeTests.cs | `IdempotentReplayDoesNotConsumeAgain` | `ConsumesPurchasedAllowanceExactlyOnce` |
| AssignCompanyIndustryTests.cs | `RepeatedAssignmentDoesNotDuplicateLink` | `AssignsIndustryAndAuditsOnlyOnce` |
| CreateInvitationTests.cs | `ReplayDoesNotDuplicateInvitationOrOutbox` | `CreatesAndDeliversOneDurableInvitationAcrossReplay` |
| PackagePurchaseTests.cs | `ReplayDoesNotCreateAnotherInvoice` | `CreatesImmutablePurchaseAndInvoiceOnlyOnce` |
| BillingIssuedHandleTests.cs | `IdenticalIssuedEventIsIdempotent` | `AcknowledgesIssuedInvoiceIdempotentlyWithoutPaidAccess` |
| BillingStatusHandleVerifiedBillingTests.cs | `DistinctDeliveryIdsDoNotAppendAnotherPaidPeriod` | `ActivatesPaidMembershipOnceAcrossSameAndNewDeliveryIds` |

## Mutation proof on the reduced suite

Each source fault was introduced separately, detected by the entire current suite, and restored byte-for-byte. The final restored-source run is 315/315.

| ID | Deliberate fault | Example failing test | Failed / total |
| --- | --- | --- | ---: |
| M01 | Stale versions accepted | `FN022_04_UTCID07_StaleReviewCannotApplyChange` | 14/315 |
| M02 | Allowance overspend accepted | `FN028_04_UTCID06_AiAllowanceIsCappedByPurchasedPlatformCeiling` | 2/315 |
| M03 | Approval ignores reserved quota boundary | `FN030_02_UTCID06_QuotaMustBeAvailableBeforeRestoringActiveAccess` | 2/315 |
| M04 | Failed AI replay refunds successful charge | `FN031_06_UTCID03_FailedReplayCannotRefundPreviouslySuccessfulAnswer` | 1/315 |
| M05 | Knowledge deletion ignores active processing lease | `FN031_03_UTCID03_ProcessingLeasePreventsConcurrentDeletion` | 1/315 |
| M06 | Replayed allowance consumption ignores existing ledger | `FN028_04_UTCID02_ConsumesPurchasedAllowanceExactlyOnce` | 3/315 |

SHA-256 verified **820 protected source, integration and project files unchanged** against the start of this reduction. Each mutation also has an exact restoration hash. FN/UTCID pairs remain unique and contiguous; all Facts have metadata; no Theory, InlineData, skip, mock library or reflection-based handler construction was added.

## Evidence and limits

See [final TRX](Evidence/company-final.trx), [build](Evidence/build-final.log), [test](Evidence/test-final.log), [mutation results](Evidence/mutation-results.json), [metadata audit](Evidence/metadata-audit.json), and [source integrity](Evidence/source-integrity.json). M01 through M06 logs/TRX contain deliberate failing runs as mutation evidence.

These are unit results. They do not establish PostgreSQL transaction behavior, real external-service integration, performance under load or a percentage of code coverage. Reducing test maintenance does not change the running application's performance.

```powershell
dotnet test services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/BizConnect.CompanyMembership.UnitTests.csproj -c Release
```

Execution used isolated artifacts at `E:/Project/SEP490/outputs/unit-rewrite-20261103/artifacts`. Reproducible run logs for this reduction are at `E:/Project/SEP490/outputs/unit-reduction-20261103/company-membership`.
