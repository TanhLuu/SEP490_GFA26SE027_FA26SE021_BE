using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class VerificationMoreInfoInput : VersionCommand
{
    [Required, StringLength(2000, MinimumLength = 5)]
    public string Reason { get; init; } = "";

    /// <summary>Reverification only: replaces the requested document types; the deadline restarts at 14 days.</summary>
    [MaxLength(10)]
    public string[]? DocumentTypes { get; init; }

}
