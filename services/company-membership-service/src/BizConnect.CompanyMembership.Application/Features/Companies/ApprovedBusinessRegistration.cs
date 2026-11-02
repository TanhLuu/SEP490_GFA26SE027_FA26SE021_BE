using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record ApprovedBusinessRegistration(Guid RegistrationId, BusinessRegistrationStatus Status, DateTimeOffset? ReviewedAt, IReadOnlyList<RegistrationDocumentView> Documents);
