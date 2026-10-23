using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed record MembershipPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class PackageInput : IPackageAllowances
{
    [Required, StringLength(80)] public string Code { get; init; } = "";
    [Required, StringLength(150)] public string Name { get; init; } = "";
    [StringLength(4000)] public string? Description { get; init; }
    public decimal Price { get; init; }
    [Required] public string BillingCycle { get; init; } = "";
    [JsonRequired] public long? AiQuestionsPerMonth { get; init; }
    [JsonRequired] public long? ConnectionRequestsPerMonth { get; init; }
    [JsonRequired] public long? MeetingRequestsPerMonth { get; init; }
    [JsonRequired] public long? MaxOpenBusinessNeeds { get; init; }
}
public sealed class ApplicationCreateInput
{
    public Guid TenantId { get; init; }
}
public sealed class ApplicationRejectionInput : VersionCommand { [Required, StringLength(2000)] public string Reason { get; init; } = ""; }
public sealed record MembershipOptions(IReadOnlyList<MembershipPackage> Packages, string AuthoritativeFeeStatus, string TenantValidationStatus);
public sealed record ReviewCompany(Guid CompanyId, string TaxId, string LegalName, string DisplayName,
    CompanyStatus Status, DateOnly? FoundedDate, string? Description, string? Email, string? Phone, string? Address);
public sealed record MembershipApplicationView(MembershipApplication Application, ReviewCompany Company,
    ApprovedBusinessRegistration? ApprovedBusinessRegistration = null);

// Live Platform state is mandatory for tenant-scoped business mutations.
public enum TargetTenantState { ACTIVE, NOT_FOUND, NOT_ACTIVE }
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
        var state = await validator.ValidateAsync(id, ct);
        Rules.Require(state != TargetTenantState.NOT_FOUND, 404, "TENANT_NOT_FOUND");
        Rules.Require(state != TargetTenantState.NOT_ACTIVE, 409, "TENANT_NOT_ACTIVE");
        Rules.Require(state == TargetTenantState.ACTIVE, 503, "TENANT_DEPENDENCY_UNAVAILABLE");
        return state;
    }
}
