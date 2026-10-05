using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipRulesTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void ApplicationAndInformationTransitions_AreClosed_AndOnlyDraftMoreInfoAreEditable()
    {
        var allowed = new HashSet<(MembershipApplicationStatus, MembershipApplicationStatus)>
        {
            (MembershipApplicationStatus.DRAFT, MembershipApplicationStatus.SUBMITTED),
            (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.NEED_MORE_INFO),
            (MembershipApplicationStatus.NEED_MORE_INFO, MembershipApplicationStatus.SUBMITTED),
            (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.REJECTED),
            (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.APPROVED)
        };
        foreach (var from in Enum.GetValues<MembershipApplicationStatus>())
        {
            Assert.Equal(from is MembershipApplicationStatus.DRAFT or MembershipApplicationStatus.NEED_MORE_INFO, MembershipRules.Editable(from));
            foreach (var to in Enum.GetValues<MembershipApplicationStatus>()) Assert.Equal(allowed.Contains((from, to)), MembershipRules.Transition(from, to));
        }
        foreach (var from in Enum.GetValues<InformationRequestStatus>())
        foreach (var to in Enum.GetValues<InformationRequestStatus>())
            Assert.Equal((from, to) is (InformationRequestStatus.OPEN, InformationRequestStatus.RESPONDED) or (InformationRequestStatus.RESPONDED, InformationRequestStatus.CLOSED), MembershipRules.InformationTransition(from, to));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void Completeness_RequiresMeaningfulInformation_AndDocumentLinkedToExactApplicationSnapshot()
    {
        var app = Guid.NewGuid(); var infoId = Guid.NewGuid(); var docId = Guid.NewGuid();
        var info = new MembershipApplicationRequirement { ApplicationId = app, ApplicationRequirementId = infoId, RequirementTypeSnapshot = RequirementType.INFORMATION, IsRequiredSnapshot = true, ResponseText = " " };
        var doc = new MembershipApplicationRequirement { ApplicationId = app, ApplicationRequirementId = docId, RequirementTypeSnapshot = RequirementType.DOCUMENT, IsRequiredSnapshot = true };
        var optional = new MembershipApplicationRequirement { ApplicationId = app, ApplicationRequirementId = Guid.NewGuid(), RequirementTypeSnapshot = RequirementType.INFORMATION, IsRequiredSnapshot = false };
        Assert.Equal("REQUIRED_INFORMATION_MISSING", Assert.Throws<BusinessException>(() => MembershipRules.Complete(new[] { info, doc, optional }, Array.Empty<MembershipApplicationDocument>())).Code);
        info.ResponseText = "Meaningful answer";
        var extra = new MembershipApplicationDocument { ApplicationId = app };
        var foreign = new MembershipApplicationDocument { ApplicationId = Guid.NewGuid(), ApplicationRequirementId = docId };
        Assert.Equal("REQUIRED_DOCUMENT_MISSING", Assert.Throws<BusinessException>(() => MembershipRules.Complete(new[] { info, doc, optional }, new[] { extra, foreign })).Code);
        MembershipRules.Complete(new[] { info, doc, optional }, new[] { new MembershipApplicationDocument { ApplicationId = app, ApplicationRequirementId = docId } });
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void Snapshots_CopyDefinitions_AndTierSelectionIsActiveSameTenant_WithoutFeeOrLegalAuthority()
    {
        var tenant = Guid.NewGuid();
        var requirement = new MembershipRequirement { MembershipRequirementId = Guid.NewGuid(), TenantId = tenant, Code = "ORIGINAL", Name = "Original",
            RequirementType = RequirementType.DOCUMENT, IsRequired = true, Status = ActiveStatus.ACTIVE };
        var snapshot = MembershipRules.Snapshot(Guid.NewGuid(), requirement, DateTimeOffset.UtcNow);
        requirement.Code = "CHANGED"; requirement.Name = "Changed"; requirement.RequirementType = RequirementType.INFORMATION; requirement.IsRequired = false; requirement.Status = ActiveStatus.INACTIVE;
        Assert.Equal("ORIGINAL", snapshot.RequirementCodeSnapshot); Assert.Equal("Original", snapshot.RequirementNameSnapshot);
        Assert.Equal(RequirementType.DOCUMENT, snapshot.RequirementTypeSnapshot); Assert.True(snapshot.IsRequiredSnapshot);
        var tier = new MembershipTier { TenantId = tenant, Status = ActiveStatus.ACTIVE };
        Assert.True(MembershipRules.TierSelectable(tenant, tier)); Assert.False(MembershipRules.TierSelectable(Guid.NewGuid(), tier));
        tier.Status = ActiveStatus.INACTIVE; Assert.False(MembershipRules.TierSelectable(tenant, tier));
        var responseFields = typeof(InformationResponseInput).GetProperties().Select(x => x.Name).ToArray();
        Assert.DoesNotContain("RequirementNameSnapshot", responseFields);
        Assert.DoesNotContain("IsRequiredSnapshot", responseFields);
        foreach (var forbidden in new[] { "Status", "ReviewedByAccountId", "ApprovedTierId", "SubmittedByAccountId", "CompanyId" })
            Assert.DoesNotContain(forbidden, typeof(ApplicationCreateInput).GetProperties().Select(x => x.Name));
    }
}
