using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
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
