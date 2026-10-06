using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Invitations.Queries.ListInvitations;

public sealed record ListInvitationsQuery(ScopeType TargetScopeType, Guid TargetScopeId, AccessInvitationStatus? Status, string? InviteeEmail, int PageNumber, int PageSize) : IQuery<Page<InvitationView>>;
