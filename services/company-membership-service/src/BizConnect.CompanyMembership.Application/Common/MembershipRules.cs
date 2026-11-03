using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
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
