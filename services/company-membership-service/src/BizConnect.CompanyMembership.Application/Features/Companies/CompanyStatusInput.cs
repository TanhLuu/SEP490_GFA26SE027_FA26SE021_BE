using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed class CompanyStatusInput : VersionCommand
{
    [Required, StringLength(500)]
    public string Reason { get; init; } = "";
}
