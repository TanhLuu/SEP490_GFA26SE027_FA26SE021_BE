using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipActionInput : VersionCommand
{
    [Required, StringLength(2000)]
    public string Reason { get; init; } = "";
}
