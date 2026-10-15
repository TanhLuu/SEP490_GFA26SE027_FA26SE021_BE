using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;


public sealed class RiskWorkflowTests
{
    [Fact]
    public async Task MembershipLifecycleAndJoiningAuthority()
    {
        new MembershipRulesTests().JoinTransitionsOnlyAllowSubmissionAcceptanceRejection();
        new MembershipRulesTests().PackageSelectionRequiresActiveSameTenantAndJoiningCannotAssignAuthority();
        new InvitationRulesTests().ExpiryAndTransitions_AreClosed_AndCallerCannotAssignProvenanceOrSystemFields();
        new Phase5RulesTests().LifecycleMatrix_OnlyExplicitTransitionsAndReviewedReactivation();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task FeePolicyAndFinancialCorrelationFailClosed()
    {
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
        new Phase5RulesTests().RequestContracts_RequireVersionReasonAndContactName();
        await Task.CompletedTask;
    }
    [Fact]
    public async Task ActiveOfferEligibility()
    {
        new Phase5RulesTests().OfferVisibility_RequiresActiveMembershipAndHalfOpenUtcPeriod();
        await Task.CompletedTask;
    }
}
