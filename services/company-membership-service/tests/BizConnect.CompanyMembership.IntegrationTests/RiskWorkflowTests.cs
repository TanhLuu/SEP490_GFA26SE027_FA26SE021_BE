using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class RiskWorkflowTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task RegistrationDecisionAtomicityAndCompanyProfilePrivacy()
    {
        await new RegistrationWorkflowTests(fixture).MoreInfoCycle_Approval_IsAtomic_OutboxIsMinimal_AndNoMembershipIsCreated();
        await new RegistrationWorkflowTests(fixture).Supplement_RequiresReason_PreservesPendingCompany_AndEvidence();
        await new RegistrationWorkflowTests(fixture).ApprovalFailureAfterSqlSave_RollsBackCompanyRegistrationHistoryAndOutbox();
        await new RegistrationWorkflowTests(fixture).CompetingApprovals_OnlyOneCommits_AndDuplicateEventCannotEscapeConcurrency();
        await new CompanyProfileTests(fixture).OwnerProfile_FlatContacts_Industries_Version_AndLegalFields();
        await new CompanyProfileTests(fixture).EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds();
        await new CompanyProfileTests(fixture).PublicProjection_OnlyActiveIdentityAndIndustries_NoPrivateCompanyFields();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task MembershipJoiningSaDossierAndTenantIsolation()
    {
        await new MembershipWorkflowTests(fixture).PackageCatalog_IsTenantScoped_Unique_Versioned_AndCycleImmutable();
        await new MembershipWorkflowTests(fixture).DraftUsesSaApprovedDossierWithoutTenantSnapshots();
        await new MembershipWorkflowTests(fixture).SaApprovedDossierCanSubmitAndRetiredWritersAreUnavailable();
        await new MembershipWorkflowTests(fixture).AssociationRejectsJoinWithoutChangingSaBusinessApproval();
        await new MembershipWorkflowTests(fixture).Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed();
        await new MembershipWorkflowTests(fixture).NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications();
        await new MembershipWorkflowTests(fixture).TransactionsRollBackJoinCreationAndSubmissionAfterSqlFailure();
        await new MembershipWorkflowTests(fixture).CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task RequiredFeeEligibilityPolicyAndConcurrentDecisions()
    {
        await new MembershipApprovalTests(fixture).ApprovalWithoutFeePolicy_CreatesUnpurchasedMembershipAndRejectsDuplicates();
        await new MembershipApprovalTests(fixture).ApprovalAndPurchase_IgnoreLegacyFeePolicyWithoutGrantingFreeAccess();
        await new MembershipApprovalTests(fixture).AcceptanceRevalidatesSaApprovalAndActiveCompany();
        await new MembershipApprovalTests(fixture).ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task PaidInboxAtomicityCorrelationIdempotencyAndRecovery()
    {
        await new MembershipApprovalTests(fixture).PaidEvent_IsAtomicInboxActivation_IdempotentUnderConcurrentSameAndDistinctEventIds();
        await new MembershipApprovalTests(fixture).WrongCorrelationsUnsupportedContractsAndNonPaidEvents_NeverActivateOrCancel();
        await new MembershipApprovalTests(fixture).FailedPaidCorrelation_CanRecoverAfterInvoiceReferenceExists_AndStaleWritesCannotOverwriteActivation();
        await new MembershipApprovalTests(fixture).AfterSqlFailure_RollsBackApprovalAndPaidInboxHistoryOutboxAtomically();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task DirectMembershipLifecycleAndFinancialBoundary()
    {
        await new MembershipManagementTests(fixture).DirectLifecycle_ReasonVersionHistoryAndExpiredRestore();
        await new MembershipManagementTests(fixture).DirectActions_EnforceTenantOwnerAndRoleIsolation();
        await new MembershipManagementTests(fixture).ConcurrentInstances_OneDirectLifecycleWinner();
        await Task.CompletedTask;
    }

}