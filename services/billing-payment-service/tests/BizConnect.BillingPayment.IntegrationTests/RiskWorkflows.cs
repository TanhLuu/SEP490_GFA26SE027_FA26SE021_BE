using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class RiskWorkflows(PostgreSqlFixture fixture)
{
    [Fact] public async System.Threading.Tasks.Task I5_PaymentLaunchAndQuery()
    {
        await new PaymentWorkflowTests(fixture).PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts();
        await new PaymentWorkflowTests(fixture).PaymentAccess_RejectsOverridesForeignScopesMissingConfigurationAndClosedInvoicesWithoutCallingProvider();
        await new PaymentWorkflowTests(fixture).UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority();
        await new PaymentWorkflowTests(fixture).VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay();
        await new PaymentWorkflowTests(fixture).PlatformAndEventDestinations_UseAuthoritativePayeeAndPlatformNeverUsesTenantConfiguration();
    }
    [Fact] public async System.Threading.Tasks.Task I6_VerifiedFullSettlement()
    {
        await new PaymentWorkflowTests(fixture).SignedWebhook_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent();
        await new PaymentWorkflowTests(fixture).InvalidWebhook_SignatureMalformedForeignOrderAndAmountMismatchCannotMutateMoney();
        await new PaymentWorkflowTests(fixture).SmallerPersistedOrderCannotAllocatePartOfInvoice();
    }
    [Fact] public async System.Threading.Tasks.Task I7_PaymentRacesReplayRollback()
    {
        await new PaymentWorkflowTests(fixture).ConcurrentWebhooks_AcrossIndependentHostsApplyOneTransactionAllocationHistoryAndOutbox();
        await new PaymentWorkflowTests(fixture).ConcurrentRefreshAndWebhook_UseCommittedStateInsteadOfStaleSnapshot();
        await new PaymentWorkflowTests(fixture).DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates();
        await new PaymentWorkflowTests(fixture).SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry();
    }
    [Fact] public async System.Threading.Tasks.Task I8_ReceiptReadAndUserBoundary()
    {
        await new FinancialLifecycleTests(fixture).Receipt_AutomaticallyIssuedOnceAndReadableAcrossHosts();
        await new FinancialLifecycleTests(fixture).Receipt_PendingPaymentsHaveNoReceiptAndManualIssuanceIsUnavailable();
        await new FinancialLifecycleTests(fixture).Phase5SwaggerAndRuntimeAuth_AreProtectedWithoutBypass();
        await new UserBoundaryAssertions(fixture).ProductionUserAdapterUsesLiveIamAndNeverIdentityHeaders();
    }

}
