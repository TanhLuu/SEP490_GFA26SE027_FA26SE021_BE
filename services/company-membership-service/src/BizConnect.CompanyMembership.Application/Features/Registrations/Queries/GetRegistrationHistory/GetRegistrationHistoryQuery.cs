using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;

public sealed record GetRegistrationHistoryQuery(Guid RegistrationId, bool Admin) : IQuery<IReadOnlyList<BusinessRegistrationHistory>>;
