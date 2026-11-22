using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ListAssociationLegalQueue;
public sealed record ListAssociationLegalQueueQuery(string? status) : IRequest<IReadOnlyList<AssociationVerificationQueueItem>>;
