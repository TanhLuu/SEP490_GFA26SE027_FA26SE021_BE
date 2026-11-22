using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
public sealed record GetRegistrationHistoryQuery(Guid RegistrationId, bool Admin) : IQuery<IReadOnlyList<BusinessRegistrationHistoryView>>;
