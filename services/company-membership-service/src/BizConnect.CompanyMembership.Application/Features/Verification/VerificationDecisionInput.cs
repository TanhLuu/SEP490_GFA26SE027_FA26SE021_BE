using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class VerificationDecisionInput : VersionCommand
{
    [StringLength(2000)]
    public string? Reason { get; init; }
}
