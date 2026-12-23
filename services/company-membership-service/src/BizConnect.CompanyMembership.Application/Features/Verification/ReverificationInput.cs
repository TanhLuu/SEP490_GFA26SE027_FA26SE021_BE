using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
/// <summary>The deadline is always 14 days, and the documents decide whether missing it suspends the company: all mandatory
/// or all optional, never both.</summary>
public sealed class ReverificationInput
{
    [Required, StringLength(2000, MinimumLength = 10)]
    public string Reason { get; init; } = "";

    [Required, MinLength(1), MaxLength(10)]
    public string[] DocumentTypes { get; init; } = [];
}
