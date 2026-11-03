using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
/// <summary>Values the owner asks the platform to change; null leaves a value as it is.</summary>
public class ChangeRequestInput
{
    [Required, StringLength(2000, MinimumLength = 10)]
    public string Reason { get; init; } = "";

    [StringLength(255)]
    public string? LegalName { get; init; }

    [StringLength(50)]
    public string? TaxId { get; init; }

    [StringLength(255)]
    public string? DisplayName { get; init; }

    [StringLength(320)]
    public string? Email { get; init; }

    [StringLength(50)]
    public string? Phone { get; init; }

    [StringLength(500)]
    public string? Address { get; init; }
    public DateOnly? FoundedDate { get; init; }
}
