using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;
public sealed record CommunityParticipantNamesQuery(Guid TenantId, ParticipantDirectoryRequest Request) : IQuery<IReadOnlyList<ParticipantName>>;
