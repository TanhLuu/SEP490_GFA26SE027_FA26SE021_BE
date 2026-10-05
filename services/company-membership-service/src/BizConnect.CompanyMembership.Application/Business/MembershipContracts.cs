using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed record MembershipPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
public sealed class TierInput
{
    [Required, StringLength(80)] public string Code { get; init; } = "";
    [Required, StringLength(150)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
}
public sealed class BenefitInput
{
    [Required, StringLength(200)] public string BenefitName { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    public int SortOrder { get; init; }
}
public sealed class RequirementInput
{
    [Required, StringLength(80)] public string Code { get; init; } = "";
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    [Required] public RequirementType? RequirementType { get; init; }
    public bool IsRequired { get; init; }
    public int SortOrder { get; init; }
    public long? Version { get; init; }
}
public sealed class ApplicationCreateInput
{
    public Guid TenantId { get; init; }
    public Guid? RequestedTierId { get; init; }
}
public sealed class ApplicationUpdateInput : VersionCommand { public Guid? RequestedTierId { get; init; } }
public sealed class InformationResponseInput : VersionCommand { [StringLength(4000)] public string? ResponseText { get; init; } }
public sealed class ApplicationDocumentInput : VersionCommand
{
    public Guid? ApplicationRequirementId { get; init; }
    [Required, StringLength(80)] public string DocumentType { get; init; } = "";
    [Required, StringLength(255)] public string FileName { get; init; } = "";
    [Required, StringLength(500)] public string ObjectKey { get; init; } = "";
    [Required, RegularExpression("^[a-fA-F0-9]{64}$")] public string ChecksumSha256 { get; init; } = "";
}
public sealed class MoreInformationInput : VersionCommand { [Required, StringLength(4000)] public string Message { get; init; } = ""; }
public sealed class InformationRequestResponseInput : VersionCommand { [Required, StringLength(4000)] public string ResponseMessage { get; init; } = ""; }
public sealed class ApplicationRejectionInput : VersionCommand { [Required, StringLength(2000)] public string Reason { get; init; } = ""; }
public sealed record MembershipOptions(IReadOnlyList<MembershipTier> Tiers, IReadOnlyList<MembershipTierBenefit> Benefits,
    IReadOnlyList<MembershipRequirement> Requirements, string AuthoritativeFeeStatus, string TenantValidationStatus);
public sealed record ReviewCompany(Guid CompanyId, string TaxId, string LegalName, string DisplayName,
    CompanyStatus Status, DateOnly? FoundedDate, string? WebsiteUrl, string? Description, string? CompanySize);
public sealed record MembershipApplicationView(MembershipApplication Application, ReviewCompany Company, MembershipTier? RequestedTier,
    IReadOnlyList<MembershipApplicationRequirement> Requirements, IReadOnlyList<MembershipApplicationDocument> Documents,
    IReadOnlyList<MembershipInformationRequest> InformationRequests);

// Application port only, NOT an invented Platform HTTP/gRPC contract.
// NOT_VERIFIED implements the prompt's "where supported" exception; never represents ACTIVE evidence.
public enum TargetTenantState { NOT_VERIFIED, ACTIVE, NOT_FOUND, NOT_ACTIVE }
public interface ITargetTenantValidation
{
    Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct);
}
public static class MembershipRules
{
    public static bool Editable(MembershipApplicationStatus state) => state is MembershipApplicationStatus.DRAFT or MembershipApplicationStatus.NEED_MORE_INFO;
    public static bool Transition(MembershipApplicationStatus from, MembershipApplicationStatus to) => (from, to) switch
    {
        (MembershipApplicationStatus.DRAFT, MembershipApplicationStatus.SUBMITTED) => true,
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.NEED_MORE_INFO or MembershipApplicationStatus.REJECTED or MembershipApplicationStatus.APPROVED) => true,
        (MembershipApplicationStatus.NEED_MORE_INFO, MembershipApplicationStatus.SUBMITTED) => true,
        _ => false
    };
    public static bool InformationTransition(InformationRequestStatus from, InformationRequestStatus to) =>
        (from, to) is (InformationRequestStatus.OPEN, InformationRequestStatus.RESPONDED) or (InformationRequestStatus.RESPONDED, InformationRequestStatus.CLOSED);
    public static bool TierSelectable(Guid tenantId, MembershipTier tier) => tier.TenantId == tenantId && tier.Status == ActiveStatus.ACTIVE;
    public static MembershipApplicationRequirement Snapshot(Guid applicationId, MembershipRequirement requirement, DateTimeOffset now) => new()
    {
        ApplicationRequirementId = Guid.NewGuid(), ApplicationId = applicationId, RequirementId = requirement.MembershipRequirementId,
        RequirementCodeSnapshot = requirement.Code, RequirementNameSnapshot = requirement.Name,
        RequirementTypeSnapshot = requirement.RequirementType, IsRequiredSnapshot = requirement.IsRequired,
        CreatedAt = now, UpdatedAt = now
    };
    public static void Complete(IReadOnlyList<MembershipApplicationRequirement> requirements, IReadOnlyList<MembershipApplicationDocument> documents)
    {
        foreach (var required in requirements.Where(x => x.IsRequiredSnapshot))
        {
            if (required.RequirementTypeSnapshot == RequirementType.INFORMATION)
                Rules.Require(!string.IsNullOrWhiteSpace(required.ResponseText), 409, "REQUIRED_INFORMATION_MISSING");
            else
                Rules.Require(documents.Any(x => x.ApplicationId == required.ApplicationId &&
                    x.ApplicationRequirementId == required.ApplicationRequirementId), 409, "REQUIRED_DOCUMENT_MISSING");
        }
    }
    public static async Task<TargetTenantState> TenantAsync(ITargetTenantValidation validator, Guid id, CancellationToken ct)
    {
        Rules.Require(id != Guid.Empty, 400, "INVALID_TENANT_ID");
        var state = await validator.ValidateAsync(id, ct); // A supported but unavailable adapter must throw safe503, never return NOT_VERIFIED.
        Rules.Require(state != TargetTenantState.NOT_FOUND, 404, "TENANT_NOT_FOUND");
        Rules.Require(state != TargetTenantState.NOT_ACTIVE, 409, "TENANT_NOT_ACTIVE");
        Rules.Require(state is TargetTenantState.ACTIVE or TargetTenantState.NOT_VERIFIED, 503, "TENANT_DEPENDENCY_UNAVAILABLE");
        return state;
    }
}
