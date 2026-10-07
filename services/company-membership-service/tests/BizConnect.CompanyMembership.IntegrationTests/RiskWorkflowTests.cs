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
        await new PersistenceTests(fixture).TenantCatalogs_TagsRequirementsCompositeKeysAndVersionAdvance();
        await new PersistenceTests(fixture).Application_RequirementSnapshotOptionalDocumentAndForeignKeySafety();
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
    public async Task MembershipApplicationSnapshotsEvidenceReviewAndTenantIsolation()
    {
        await new MembershipWorkflowTests(fixture).Catalog_IsTenantScoped_Unique_Descriptive_AndDiscoveryUsesOnlyActiveDefinitions();
        await new MembershipWorkflowTests(fixture).DraftSnapshots_AreImmutable_AndNewDefinitionsAffectOnlyFutureApplications();
        await new MembershipWorkflowTests(fixture).Completeness_EnforcesSnapshotInformationAndLinkedDocuments_AndSubmittedEvidenceIsImmutable();
        await new MembershipWorkflowTests(fixture).MoreInfo_MultipleRounds_RequireResponsesAndCompleteness_ThenRejectWithoutMembershipOrCompanyChanges();
        await new MembershipWorkflowTests(fixture).Authorization_Idor_MassAssignment_AndIamDependencyRemainFailClosed();
        await new MembershipWorkflowTests(fixture).NonActiveCompanies_AndTargetValidationPortErrors_BlockNewAndSubmittedApplications();
        await new MembershipWorkflowTests(fixture).Transactions_RollBackDraftSnapshotsMoreInfoAndResubmit_AfterSqlWasWritten();
        await new MembershipWorkflowTests(fixture).CompetingReviewCommands_CommitExactlyOneRound_AndMapConflict();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task InvitationTraceabilityTerminalDecisionsAndRollback()
    {
        await new InvitationWorkflowTests(fixture).Acceptance_CreatesExactLinkedDraft_AtAcceptanceSnapshots_AndReusesPhase3Workflow();
        await new InvitationWorkflowTests(fixture).CreationAndAcceptance_ValidateCompanyTierAndExpiry_WithoutDefaultOrDuplicatePolicy();
        await new InvitationWorkflowTests(fixture).DeclineCancelAndEffectiveExpiry_PreserveTerminalStates_AndExpiryCommitsDespite409();
        await new InvitationWorkflowTests(fixture).InvitationAuthorization_IsScoped_RejectsMassAssignment_AndIamFailureDoesNotMutate();
        await new InvitationWorkflowTests(fixture).CompetingAccepts_AndAcceptVersusCancel_CommitOneTerminalDecision();
        await new InvitationWorkflowTests(fixture).AcceptanceFailureAfterSqlSave_RollsBackInvitationApplicationAndSnapshotsTogether();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task FreeApprovalEligibilityFeePolicyAndConcurrentDecisions()
    {
        await new MembershipApprovalTests(fixture).FreeApproval_IsAtomicActive_AndDuplicatesOrExistingRelationshipCannotCreateSecondMembership();
        await new MembershipApprovalTests(fixture).RuleOutageOrMultipleRules_AbortApprovalAndCannotGrantFreeMembership();
        await new MembershipApprovalTests(fixture).ApprovalRevalidatesRequiredSnapshotEvidence_CompanyAndApprovedTier();
        await new MembershipApprovalTests(fixture).ConcurrentApprovals_CommitOneMembershipAndOneDecisionOnly();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task PaidApprovalProvisioningRecoveryAuthorizationAndTraceability()
    {
        await new MembershipApprovalTests(fixture).PaidApproval_RequiresExplicitFutureUtcDue_UsesApplicationObligation_AndNeverActivatesOnInvoiceCreation();
        await new MembershipApprovalTests(fixture).InvoiceTimeout_IsDurablePending_RecoveryReadsSameSource_And200RetryReusesOriginalDue();
        await new MembershipApprovalTests(fixture).LostCreateResponse_ReconcilesLookupWithoutSecondSend_ConflictsAnd422NeverConvertToFree();
        await new MembershipApprovalTests(fixture).ApprovalAndRetry_AuthorizationIsolationMassAssignmentAndStaleVersionsAreEnforced();
        await new MembershipApprovalTests(fixture).InvitationLinkedApplicationApproval_PreservesTraceabilityAndUsesApplicationFeeIdentity();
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
    public async Task MembershipLifecycleChangeRequestsAndFinancialTierBoundary()
    {
        await new MembershipManagementTests(fixture).Lifecycle_ExplicitVersionedActions_ExpiryTerm_ReactivationLeaveAndImmutableHistory();
        await new MembershipManagementTests(fixture).ChangeRequests_TenantOwnerRoleAndStateIsolation_RejectCancelAndDuplicateProtection();
        await new MembershipManagementTests(fixture).TierChanges_FreeAdministrativeUpgradeDowngrade_PaidOrAmbiguousPolicyStaysPending();
        await new MembershipManagementTests(fixture).ConcurrentInstances_OneLifecycleWinner_OnePrimaryWinner_AndOnePendingRequest();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task MembershipContactsTagsUnitsOffersAndScopedManagement()
    {
        await new MembershipManagementTests(fixture).Contacts_AtomicPrimarySwitch_ParentVersion_TenantOwnerReadAndGlobalDataPreserved();
        await new MembershipManagementTests(fixture).Tags_ConcurrencyStateTenantAssignmentIdempotencyAndMembershipFilter();
        await new MembershipManagementTests(fixture).Units_FlexibleHierarchy_TenantIsolation_ActiveJoinLeaveRejoinHistoryAndStateGuards();
        await new MembershipManagementTests(fixture).Offers_OnlyOwnActiveMember_PublishingPeriodAndEffectiveVisibility_NoHistoricalDelete();
        await new MembershipManagementTests(fixture).NewAdminResources_ConsistentRoleIsolationAndForeignTenantRows();
        await new MembershipManagementTests(fixture).UnitAndOfferRemainingLifecycle_UpdatesSchedulingExpiryAndReadPagination();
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
        await new BillingContractTests().ActualV1WireContract_UsesFiveFields_InternalPolicy_AndDistinctAuthPurposes();
        await new BillingContractTests().StatusFailures_TimeoutAndMalformedEvidence_AreSafeAndNeverBecomeFree();
        await new BillingContractTests().RuntimeCredentialAndDestinationBoundaries_FailClosedWithoutSending();
        await new TrustedBillingTests().ProductionClientAndSigner_AcceptedByBillingCompatibleHost_PolicyCreateRetryConflictRecoveryAnd422();
        await new TrustedBillingTests().TrustedHost_RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders();
        await new TrustedBillingApprovalTests(fixture).CompanyApproval_UsesProductionJwtAcrossHttp_FreeAndPaidPathsAndStableRecoverySource();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SelfRegistrationDiscoveryAndAssociationCompanyLookup()
        => await new DiscoveryQueryTests(fixture).SelfRegistrations_AndAssociationCompanyLookup_AreScopedAndFiltered();
}