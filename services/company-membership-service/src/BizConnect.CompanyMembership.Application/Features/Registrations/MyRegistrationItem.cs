using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
/// <summary>Applicant-facing summary of the caller's own registration (self-only list).</summary>
public sealed record MyRegistrationItem(Guid RegistrationId, Guid CompanyId, BusinessRegistrationStatus Status, string TaxId, string LegalName, string DisplayName, string? DecisionReason, DateTimeOffset? SubmittedAt, DateTimeOffset? ReviewedAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version);
