using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class VerificationMoreInfoInput : VersionCommand
{
    [Required, StringLength(2000, MinimumLength = 5)]
    public string Reason { get; init; } = "";

    /// <summary>Reverification only: replaces the requested document types and restarts the due date.</summary>
    [MaxLength(10)]
    public string[]? DocumentTypes { get; init; }

    [Range(1, 90)]
    public int? DueDays { get; init; }
}
