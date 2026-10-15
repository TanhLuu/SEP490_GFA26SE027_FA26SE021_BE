using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed record MembershipPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
public sealed class PackageInput
{
    [Required, StringLength(80)] public string Code { get; init; } = "";
    [Required, StringLength(150)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    public decimal Price { get; init; }
    [Required] public string BillingCycle { get; init; } = "";
    [StringLength(16000)] public string Benefits { get; init; } = "";
    public IReadOnlyList<PackageBenefitInput>? BenefitLimits { get; init; }
}
public sealed class ApplicationCreateInput
{
    public Guid TenantId { get; init; }
}
public sealed class ApplicationRejectionInput : VersionCommand { [Required, StringLength(2000)] public string Reason { get; init; } = ""; }
public sealed record MembershipOptions(IReadOnlyList<MembershipPackage> Packages, string AuthoritativeFeeStatus, string TenantValidationStatus);
public sealed record ReviewCompany(Guid CompanyId, string TaxId, string LegalName, string DisplayName,
    CompanyStatus Status, DateOnly? FoundedDate, string? WebsiteUrl, string? Description, string? CompanySize);
public sealed record MembershipApplicationView(MembershipApplication Application, ReviewCompany Company,
    ApprovedBusinessRegistration? ApprovedBusinessRegistration = null);

// Application port only, NOT an invented Platform HTTP/gRPC contract.
// NOT_VERIFIED implements the prompt's "where supported" exception; never represents ACTIVE evidence.
public enum TargetTenantState { NOT_VERIFIED, ACTIVE, NOT_FOUND, NOT_ACTIVE }
public interface ITargetTenantValidation
{
    Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct);
}
public static class MembershipRules
{
    public static bool Editable(MembershipApplicationStatus state) => state is MembershipApplicationStatus.DRAFT;
    public static bool Transition(MembershipApplicationStatus from, MembershipApplicationStatus to) => (from, to) switch
    {
        (MembershipApplicationStatus.DRAFT, MembershipApplicationStatus.SUBMITTED) => true,
        (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.REJECTED or MembershipApplicationStatus.APPROVED) => true,
        _ => false
    };
    public static bool PackageSelectable(Guid tenantId, MembershipPackage package) => package.TenantId == tenantId && package.Status == ActiveStatus.ACTIVE;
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
