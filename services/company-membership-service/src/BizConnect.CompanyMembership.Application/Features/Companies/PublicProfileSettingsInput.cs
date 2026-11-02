using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed class PublicProfileSettingsInput : VersionCommand
{
    [Required]
    public bool? ShowDescription { get; init; }

    [Required]
    public bool? ShowFoundedDate { get; init; }

    [Required]
    public bool? ShowEmail { get; init; }

    [Required]
    public bool? ShowPhone { get; init; }

    [Required]
    public bool? ShowAddress { get; init; }
    public bool ShowRepresentative { get; init; }
}
