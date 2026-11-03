using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public sealed class ApplicationCreateInput
{
    public Guid TenantId { get; init; }
}
