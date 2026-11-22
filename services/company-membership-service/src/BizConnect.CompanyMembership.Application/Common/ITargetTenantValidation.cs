using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public interface ITargetTenantValidation
{
    Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct);
}
