using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetConnectionParticipants;

public sealed record GetConnectionParticipantsQuery(Guid CompanyId, Guid ConnectionId) : IQuery<IReadOnlyList<CompanyRepresentative>>;
