using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public sealed class ApplicationRejectionInput : VersionCommand
{
    [Required, StringLength(2000)]
    public string Reason { get; init; } = "";
}
