using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public interface ICommunityParticipantDirectory
{
    Task<IReadOnlyList<ParticipantCompany>> ReadAsync(Guid tenant, ParticipantDirectoryRequest request, CancellationToken ct);
}
