using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
/// <summary>The company's current verified values next to the proposal, so a reviewer sees old → new.</summary>
public sealed record VerifiedValues(string LegalName, string TaxId, string DisplayName, string? Email, string? Phone, string? Address, DateOnly? FoundedDate, CompanyStatus Status);
