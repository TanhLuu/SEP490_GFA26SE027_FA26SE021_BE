using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class VerificationDecisionInput : VersionCommand
{
    [StringLength(2000)]
    public string? Reason { get; init; }

    /// <summary>The consequence the Super Admin confirmed (<see cref="VerificationConsequence.Code"/>); nothing is done when it changed.</summary>
    [StringLength(80)]
    public string? Consequence { get; init; }
}
