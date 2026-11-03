using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;
public sealed record RegistrationItem(Guid RegistrationId, Guid CompanyId, string LegalName, string DisplayName, BusinessRegistrationStatus Status, DateTimeOffset? SubmittedAt, DateTimeOffset CreatedAt);
