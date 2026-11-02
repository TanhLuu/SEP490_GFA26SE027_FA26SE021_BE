using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public class ProfileFields
{
    [Required, StringLength(255, MinimumLength = 2)]
    public string DisplayName { get; init; } = "";

    [Required, EmailAddress, StringLength(320)]
    public string? Email { get; init; }

    [Required, StringLength(50)]
    public string? Phone { get; init; }

    [Required, StringLength(500, MinimumLength = 5)]
    public string? Address { get; init; }

    [Required]
    public DateOnly? FoundedDate { get; init; }

    [Required, StringLength(4000, MinimumLength = 10)]
    public string? Description { get; init; }

    [StringLength(500)]
    public string? LogoObjectKey { get; init; }
}
