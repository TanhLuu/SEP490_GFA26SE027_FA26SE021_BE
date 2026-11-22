using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed class CompanyStatusInput : VersionCommand
{
    [Required, StringLength(500)]
    public string Reason { get; init; } = "";
}
