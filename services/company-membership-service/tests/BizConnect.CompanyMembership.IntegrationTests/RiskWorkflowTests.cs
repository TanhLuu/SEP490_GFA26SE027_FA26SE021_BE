using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class RiskWorkflowTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task PersistenceSchemaConstraintsConcurrencyAndMigrationCompatibility()
    {
        await new PersistenceTests(fixture).Migration_CreatesReconciledSchemaAndRollsBackWithoutModelDrift();
        await new PersistenceTests(fixture).Company_ModelA_SizeUniqueAndStaleWritesAreEnforced();
        await new PersistenceTests(fixture).Membership_MultipleTenants_UniquenessAndHistoryProtection();
        await new PersistenceTests(fixture).TenantCatalogs_PackageCodesUniquePerTenant();
        await new PersistenceTests(fixture).Application_VersionAndCompanyForeignKeySafety();
        await new PersistenceTests(fixture).Registration_MetadataHistoryEnumChecksAndIntegrationPayloadRoundTrip();
        await new InvitationMigrationTests(fixture).Migration2_UpgradesExistingData_RollsBackAndReapplies_AndEnforcesLinkAndPrimaryConstraints();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task RegistrationDecisionAtomicityAndCompanyProfilePrivacy()
    {
        await new RegistrationWorkflowTests(fixture).MoreInfoCycle_Approval_IsAtomic_OutboxIsMinimal_AndNoMembershipIsCreated();
        await new RegistrationWorkflowTests(fixture).Rejection_RequiresReason_PreservesPendingCompany_AndEvidence();
        await new RegistrationWorkflowTests(fixture).ApprovalFailureAfterSqlSave_RollsBackCompanyRegistrationHistoryAndOutbox();
        await new RegistrationWorkflowTests(fixture).CompetingApprovals_OnlyOneCommits_AndDuplicateEventCannotEscapeConcurrency();
        await new CompanyProfileTests(fixture).OwnerProfile_Resources_ChildIdor_Archive_Defaults_AndLegalFields();
        await new CompanyProfileTests(fixture).EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds();
        await new CompanyProfileTests(fixture).PublicProjection_RequiresActivePublicPolicy_AndNeverLeaksRestrictedChildren();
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
    public async Task InvitationTraceabilityTerminalDecisionsAndRollback()
    {
        await new InvitationWorkflowTests(fixture).AcceptanceCreatesLinkedJoinRequestUsingSaApprovedDossier();
        await new InvitationWorkflowTests(fixture).CreationAndAcceptance_ValidateCompanyPackageAndExpiry_WithoutDefaultOrDuplicatePolicy();
        await new InvitationWorkflowTests(fixture).DeclineCancelAndEffectiveExpiry_PreserveTerminalStates_AndExpiryCommitsDespite409();
        await new InvitationWorkflowTests(fixture).InvitationAuthorization_IsScoped_RejectsMassAssignment_AndIamFailureDoesNotMutate();
        await new InvitationWorkflowTests(fixture).CompetingAccepts_AndAcceptVersusCancel_CommitOneTerminalDecision();
        await new InvitationWorkflowTests(fixture).AcceptanceFailureAfterSqlSaveRollsBackInvitationAndJoinRequest();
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
    public async Task PaidApprovalProvisioningRecoveryAuthorizationAndTraceability()
    {
        await new MembershipApprovalTests(fixture).OwnerPurchase_UsesSeparateObligationAndImmutablePrice_WithoutActivation();
        await new MembershipApprovalTests(fixture).PurchaseTimeout_IsDurablePending_AndRetryReusesOriginalDue();
        await new MembershipApprovalTests(fixture).LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree();
        await new MembershipApprovalTests(fixture).ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced();
        await new MembershipApprovalTests(fixture).InvitationApplication_PreservesTraceabilityAndUsesSeparatePurchaseObligation();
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
    public async Task MembershipLifecycleChangeRequestsAndFinancialPackageBoundary()
    {
        await new MembershipManagementTests(fixture).Lifecycle_ExplicitVersionedActions_ExpiryTerm_ReactivationLeaveAndImmutableHistory();
        await new MembershipManagementTests(fixture).ChangeRequests_TenantOwnerRoleAndStateIsolation_RejectCancelAndDuplicateProtection();
        await new MembershipManagementTests(fixture).LegacyPackageChanges_CannotBypassPaidPurchase();
        await new MembershipManagementTests(fixture).ConcurrentInstances_OneLifecycleWinner_OnePrimaryWinner_AndOnePendingRequest();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task MembershipContactsOffersAndScopedManagement()
    {
        await new MembershipManagementTests(fixture).Contacts_AtomicPrimarySwitch_ParentVersion_TenantOwnerReadAndGlobalDataPreserved();
        await new MembershipManagementTests(fixture).Offers_OnlyOwnActiveMember_PublishingPeriodAndEffectiveVisibility_NoHistoricalDelete();
        await new MembershipManagementTests(fixture).NewAdminResources_ConsistentRoleIsolationAndForeignTenantRows();
        await new MembershipManagementTests(fixture).OfferRemainingLifecycle_UpdatesSchedulingExpiryAndReadPagination();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task HttpAuthorizationDestinationSwaggerAndLiveness()
    {
        await new AuthorizationTests(fixture).TrustedIamResponses_EnforceActorScopeAndVerifiedEmail_IgnoreSpoofedHeaders();
        await new AuthorizationTests(fixture).Adapter_DeniesUnapprovedDestination_RedirectsAndMalformedEvidence();
        await new AuthorizationTests(fixture).Swagger_DocumentsImplementedBusinessRoutes_AndScopedBearerSecurity();
        await new HealthTests().Health_ReturnsOk_WithoutDatabaseConnection();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task TrustedRs256BillingHttpPolicyInvoiceAndFailureSemantics()
    {
        await new BillingContractTests().InvoiceWireContract_UsesDistinctCreateAndReadAuthPurposes();
        await new BillingContractTests().StatusFailures_TimeoutAndMalformedEvidence_AreSafeAndNeverBecomeFree();
        await new BillingContractTests().RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending();
        await new TrustedBillingTests().ProductionClientAndSigner_AcceptedByBillingCompatibleHost_CreateRetryConflictRecoveryAnd422();
        await new TrustedBillingTests().TrustedHost_RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders();
        await new TrustedBillingApprovalTests(fixture).OwnerPurchase_UsesVerifiedBillingAndSeparateObligation();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SelfRegistrationDiscoveryAndAssociationCompanyLookup()
        => await new DiscoveryQueryTests(fixture).SelfRegistrations_AndAssociationCompanyLookup_AreScopedAndFiltered();
}