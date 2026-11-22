using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public static class MembershipRules
{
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
