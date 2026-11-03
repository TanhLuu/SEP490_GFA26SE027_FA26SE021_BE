using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record ApprovedBusinessRegistration(Guid RegistrationId, BusinessRegistrationStatus Status, DateTimeOffset? ReviewedAt, IReadOnlyList<RegistrationDocumentView> Documents);
