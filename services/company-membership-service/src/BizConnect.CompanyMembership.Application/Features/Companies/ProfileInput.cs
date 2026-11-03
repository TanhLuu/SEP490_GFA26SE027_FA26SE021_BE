using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>The values an owner changes freely. Identity and contact values change only through a verification case.</summary>
public sealed class ProfileInput : VersionCommand
{
    [Required, StringLength(4000, MinimumLength = 10)]
    public string? Description { get; init; }

    [StringLength(500)]
    public string? LogoObjectKey { get; init; }
}
