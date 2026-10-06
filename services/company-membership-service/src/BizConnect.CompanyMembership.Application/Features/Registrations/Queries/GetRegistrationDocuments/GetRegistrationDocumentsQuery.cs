using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;

public sealed record GetRegistrationDocumentsQuery(Guid RegistrationId, bool Admin) : IQuery<IReadOnlyList<BusinessRegistrationDocument>>;
