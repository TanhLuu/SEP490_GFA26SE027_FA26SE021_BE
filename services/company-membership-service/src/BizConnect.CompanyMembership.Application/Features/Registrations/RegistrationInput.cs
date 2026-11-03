using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public sealed class RegistrationInput : ProfileFields
{
    [Required, StringLength(50)]
    public string TaxId { get; init; } = "";

    [Required, StringLength(255, MinimumLength = 2)]
    public string LegalName { get; init; } = "";
    public long? Version { get; init; }
    public long? CompanyVersion { get; init; }

    [MaxLength(20)]
    public Guid[]? IndustryIds { get; init; }
}
