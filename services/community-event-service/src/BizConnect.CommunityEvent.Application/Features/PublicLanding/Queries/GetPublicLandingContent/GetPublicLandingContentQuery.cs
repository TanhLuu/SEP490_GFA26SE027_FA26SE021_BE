using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicLandingContent;
public sealed record GetPublicLandingContentQuery(Guid TenantId, int EventLimit, int ArticleLimit) : IRequest<PublicLandingContent>;
