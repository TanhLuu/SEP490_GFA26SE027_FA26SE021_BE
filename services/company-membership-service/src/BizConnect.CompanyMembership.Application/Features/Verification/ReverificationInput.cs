using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class ReverificationInput
{
    [Required, StringLength(2000, MinimumLength = 10)]
    public string Reason { get; init; } = "";

    [Required, MinLength(1), MaxLength(10)]
    public string[] DocumentTypes { get; init; } = [];

    [Range(1, 90)]
    public int DueDays { get; init; } = CompanyVerificationRules.DefaultDueDays;

    [Required]
    public VerificationSeverity? Severity { get; init; }
}
