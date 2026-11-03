using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipActionInput : VersionCommand
{
    [Required, StringLength(2000)]
    public string Reason { get; init; } = "";
}
