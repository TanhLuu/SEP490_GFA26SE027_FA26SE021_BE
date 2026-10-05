using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Trait("Category", "PostgreSql")]
[Collection("PostgreSql verification")]
public sealed class PostgreSqlCharacterizationTests
{
    [PostgreSqlFact]
    public async Task CancellationAndLateWorker()
    {
        using var provider = new PostgreSqlTestScope();
        var tests = new SubscriptionSchemaCharacterizationTests();
        await tests.CancellationIntent_SurvivesReload_AndDiffersFromNaturalExpiry(0);
        await tests.CancellationIntent_SurvivesReload_AndDiffersFromNaturalExpiry(6);
        await tests.PendingCancellation_PreservesReasonAndProcessingTime_AndNeverActivates();
    }

    [PostgreSqlFact]
    public async Task InitialRenewChangePlan_JsonbAndPaidFuture()
    {
        using var provider = new PostgreSqlTestScope();
        var tests = new SubscriptionApiTests();
        await tests.RegistrationThroughFutureTerm_EndToEndPreservesHistoryAndIsolation(false, true);
        await tests.RegistrationThroughFutureTerm_EndToEndPreservesHistoryAndIsolation(true, false);
        await tests.RegistrationThroughFutureTerm_EndToEndPreservesHistoryAndIsolation(true, true);
    }

    [PostgreSqlFact]
    public async Task ClosedTenantEdges()
    {
        using var provider = new PostgreSqlTestScope();
        var tests = new SubscriptionSchemaCharacterizationTests();
        await tests.ClosedTenant_IsSkippedByTransition_WithPaidFutureOrScheduledCancellation(false);
        await tests.ClosedTenant_IsSkippedByTransition_WithPaidFutureOrScheduledCancellation(true);
    }

    [PostgreSqlFact]
    public async Task TransientOutboxSchedule()
    {
        using var provider = new PostgreSqlTestScope();
        await new OutboxPersistenceCharacterizationTests().TransientSchedule_SurvivesFreshScope_AndUsesFailureTimeRatherThanCreationTime();
    }

    [PostgreSqlFact]
    public async Task TerminalOutboxExclusion()
    {
        using var provider = new PostgreSqlTestScope();
        await new OutboxPersistenceCharacterizationTests().TerminalBusinessFailure_SurvivesFreshScope_AndHigherRetryLimitNeverReenablesIt();
    }

    [PostgreSqlFact]
    public async Task ExhaustedOutbox()
    {
        using var provider = new PostgreSqlTestScope();
        await new OutboxPersistenceCharacterizationTests().ExhaustedTransient_IsRetained_AndHigherLimitCanReenableItOnlyWhenDue();
    }

    [PostgreSqlFact]
    public async Task PlanVersionRollback()
    {
        using var provider = new PostgreSqlTestScope();
        await new PlatformCatalogApiTests().CreateSuccessor_WhenInsertFails_RollsBackPredecessorClose();
    }

    [PostgreSqlFact]
    public async Task ApprovalRollbackAfterWritesBeforeCommit()
    {
        using var provider = new PostgreSqlTestScope();
        await new AssociationRegistrationApiTests().Approve_WhenSaveFailsBeforeCommit_RollsBackBusinessStateAndBothOutboxRequests();
    }

    [PostgreSqlFact]
    public async Task OptimisticVersionConcurrency()
    {
        using var provider = new PostgreSqlTestScope();
        await new AssociationRegistrationApiTests().ConcurrentTrackedUpdates_UseVersionConcurrencyToken();
    }

    [PostgreSqlFact]
    public async Task SupportExportAndLifecycleSmoke()
    {
        using var provider = new PostgreSqlTestScope();
        await new TenantOperationsApiTests().OverridesUsageLifecycleSupportAndExport_PreserveTenantHistoryAndScope();
    }

    [PostgreSqlFact]
    public async Task FeaturePreferencePersistence()
    {
        using var provider = new PostgreSqlTestScope();
        await new TenantFeatureSettingsApiTests().PreferenceToggle_IsLazyAndDoesNotChangePlatformEntitlement();
    }
}
