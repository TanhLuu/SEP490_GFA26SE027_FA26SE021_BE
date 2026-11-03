using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class PackageInput : IPackageAllowances
{
    [Required, StringLength(80)]
    public string Code { get; init; } = "";

    [Required, StringLength(150)]
    public string Name { get; init; } = "";

    [StringLength(4000)]
    public string? Description { get; init; }
    public decimal Price { get; init; }

    [Required]
    public string BillingCycle { get; init; } = "";

    [JsonRequired]
    public long? AiQuestionsPerMonth { get; init; }

    [JsonRequired]
    public long? ConnectionRequestsPerMonth { get; init; }

    [JsonRequired]
    public long? MeetingRequestsPerMonth { get; init; }

    [JsonRequired]
    public long? MaxOpenBusinessNeeds { get; init; }
}
