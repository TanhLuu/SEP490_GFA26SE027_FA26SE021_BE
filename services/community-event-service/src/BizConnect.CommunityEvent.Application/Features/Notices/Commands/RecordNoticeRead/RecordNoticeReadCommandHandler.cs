using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
public sealed class RecordNoticeReadCommandHandler(INoticeRecipientStore recipients, ICommunityUnitOfWork unitOfWork, ICurrentActor actor,
    TimeProvider clock) : IRequestHandler<RecordNoticeReadCommand>
{
    public async Task Handle(RecordNoticeReadCommand command, CancellationToken ct)
    {
        var account = ContentRules.ConsumerAccount(actor);
        // Only a recipient has a row: anyone else gets 404, never another account's notice.
        var recipient = await recipients.FindAsync(command.TenantId, command.NoticeId, account, ct) ?? throw new NotFoundException();
        if (NoticeRecipientRules.MarkRead(recipient, clock.GetUtcNow()))
            await unitOfWork.SaveChangesAsync(ct);
    }
}
