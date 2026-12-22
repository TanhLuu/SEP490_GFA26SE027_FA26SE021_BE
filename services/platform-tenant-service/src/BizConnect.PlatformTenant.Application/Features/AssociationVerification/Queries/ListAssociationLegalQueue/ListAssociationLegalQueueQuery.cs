using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
public sealed record ListAssociationLegalQueueQuery(string? Status, int Page, int PageSize, DateTimeOffset? DueBy, bool ReviewOverdue = false)
    : IRequest<PagedResponse<AssociationVerificationQueueItem>>;
