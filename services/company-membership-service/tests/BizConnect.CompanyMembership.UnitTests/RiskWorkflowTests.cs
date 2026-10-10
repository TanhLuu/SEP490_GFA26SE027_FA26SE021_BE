using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;


public sealed class RiskWorkflowTests
{
    [Fact]
    public async Task MembershipLifecycleAndApplicationEvidence()
    {
        new MembershipRulesTests().ApplicationAndInformationTransitions_AreClosed_AndOnlyDraftMoreInfoAreEditable();
        new MembershipRulesTests().Completeness_RequiresMeaningfulInformation_AndDocumentLinkedToExactApplicationSnapshot();
        new MembershipRulesTests().Snapshots_CopyDefinitions_AndTierSelectionIsActiveSameTenant_WithoutFeeOrLegalAuthority();
        new InvitationRulesTests().ExpiryAndTransitions_AreClosed_AndCallerCannotAssignProvenanceOrSystemFields();
        new Phase5RulesTests().LifecycleMatrix_OnlyExplicitTransitionsAndReviewedReactivation();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task FeePolicyAndFinancialCorrelationFailClosed()
    {
        await new FeePolicyTests().Policy_ExactZeroOneDto_RejectsContradictionsMalformedFieldsAndFailureStatuses();
        new MembershipBillingRulesTests().OnlyActiveMembershipSatisfiesActiveCapabilities_AndClosedFinancialStatusesAreRecognized();
        new MembershipBillingRulesTests().InvoiceCorrelationRejectsEveryMaterialMismatchWithoutFinancialAuthority();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task TrustedBillingSignerScopesRotationAndFailClosed()
    {
        await new BillingJwtTests().ProductionSigner_ExactBillingClaimsScopesAndSignature_CacheRefreshAndRotation();
        await new BillingJwtTests().MissingInvalidOrRotatedAwaySigningConfig_FailsClosedAndDoesNotReuseCache();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task ActorValidationLegalVisibilityAndDependencyBoundaries()
    {
        await new IamJwtAssertions().SignatureClaimsRotationAndMissingTrust();
        new BusinessRulesTests().RegistrationLifecycle_AllowsRejectedCorrections_ButApprovalIsFinal();
        new BusinessRulesTests().Visibility_RequiresActiveAndExplicitPublic_AndDefaultsArePrivate();
        new BusinessRulesTests().VersionsAndOwnerDto_ProtectLegalAndSystemFields();
        await new DependencyInjectionTests().AddApplication_PreservesExistingRegistrations();
        new Phase5RulesTests().RequestContracts_RequireVersionReasonContactNameAndBoundedTagName();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task OrganizationHierarchyAndActiveOfferEligibility()
    {
        new Phase5RulesTests().Hierarchy_RejectsSelfCycleAndMissingParent_AllowsFlexibleTrees();
        new Phase5RulesTests().OfferVisibility_RequiresActiveMembershipAndHalfOpenUtcPeriod();
        await Task.CompletedTask;
    }
}
