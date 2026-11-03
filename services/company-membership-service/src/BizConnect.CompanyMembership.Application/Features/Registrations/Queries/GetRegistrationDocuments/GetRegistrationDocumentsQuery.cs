using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
public sealed record GetRegistrationDocumentsQuery(Guid RegistrationId, bool Admin) : IQuery<IReadOnlyList<RegistrationDocumentView>>;
