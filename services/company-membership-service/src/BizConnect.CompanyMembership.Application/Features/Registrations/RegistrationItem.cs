using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
/// <param name="SubmittedAt">First submission.</param>
/// <param name="LastSubmittedAt">Latest submission: the platform's review time counts from it.</param>
public sealed record RegistrationItem(Guid RegistrationId, Guid CompanyId, string LegalName, string DisplayName, string TaxId, BusinessRegistrationStatus Status, DateTimeOffset? SubmittedAt, DateTimeOffset CreatedAt, DateTimeOffset? LastSubmittedAt = null);
