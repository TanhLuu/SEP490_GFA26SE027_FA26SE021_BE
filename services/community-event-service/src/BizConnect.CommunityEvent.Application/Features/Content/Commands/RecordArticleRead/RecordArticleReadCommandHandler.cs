using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.RecordArticleRead;
public sealed class RecordArticleReadCommandHandler(ISender sender, IArticleReadStore articlePort2, TimeProvider clock, ICurrentActor actor) : IRequestHandler<RecordArticleReadCommand>
{
    public async Task Handle(RecordArticleReadCommand request, CancellationToken ct)
    {
        await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, false, false), ct);
        await articlePort2.RecordReadAsync(request.ArticleId, ContentRules.ConsumerAccount(actor), clock.GetUtcNow(), ct);
    }
}
