using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed class AiPolicyInput
{
    [Required, StringLength(4000)]
    public string Disclaimer { get; init; } = "";

    [StringLength(4000)]
    public string? NoEvidenceMessage { get; init; }

    [Range(0, long.MaxValue)]
    public long? Version { get; init; }
}
