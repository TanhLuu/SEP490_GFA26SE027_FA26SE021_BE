using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public sealed record ParticipantDirectoryRequest(IReadOnlyList<Guid>? MembershipIds = null, IReadOnlyList<Guid>? CompanyIds = null);
