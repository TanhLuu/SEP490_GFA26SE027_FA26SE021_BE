using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;
public sealed record CommunityParticipantNamesQuery(Guid TenantId, ParticipantDirectoryRequest Request) : IQuery<IReadOnlyList<ParticipantName>>;
