using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetAttachmentFile;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries.GetAttachmentFile;

/// <summary>
/// Private attachments are downloadable only by the owner of a participating company, for a visible message in
/// its conversation. Foreign companies, unknown attachments and history cleared for the account get not found.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetAttachmentFileQueryHandlerTests
{
    private readonly MessagingWorld _w = new();

    private (Message Message, MessageAttachment Attachment) Filed(Guid senderCompany, Guid? senderAccount = null, int bytes = 3)
    {
        var message = senderAccount is { } account
            ? _w.SentBy(senderCompany, account)
            : _w.Sent(senderCompany);
        var attachment = MessageAttachmentRules.Create(message.MessageId,
            new VerifiedAttachment("bao-gia.pdf", "messages/a1", "application/pdf", bytes, new string('a', 64)));
        _w.Network.Messaging.Add(attachment);
        return (message, attachment);
    }

    private Task<AttachmentFile> Open(Guid attachment, Guid? company = null) =>
        new GetAttachmentFileQueryHandler(_w.Network.Actor, _w.Network.Messaging, _w.Files)
            .Handle(new(company ?? _w.Network.Actor.CompanyId ?? _w.Network.A, attachment), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecipientParticipantDownloadsAttachment()
    {
        var (_, attachment) = Filed(_w.Network.B);

        var download = await Open(attachment.MessageAttachmentId);

        Assert.Equal(("bao-gia.pdf", "application/pdf", 3L), (download.FileName, download.ContentType, download.Content.Length));
        var opened = Assert.Single(_w.Files.Opened);
        Assert.Equal((attachment.ObjectKey, attachment.ChecksumSha256), (opened.ObjectKey, opened.ChecksumSha256));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CompanyOutsideConversationReceivesNotFound()
    {
        var (_, attachment) = Filed(_w.Network.B);
        _w.Network.ActAs(Guid.NewGuid());

        await Expect.Failure(() => Open(attachment.MessageAttachmentId, company: _w.Network.Actor.CompanyId), "ATTACHMENT_NOT_FOUND", 404);

        Assert.Empty(_w.Files.Opened);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClearedHistoryHidesAttachmentForThatAccount()
    {
        var (message, attachment) = Filed(_w.Network.B);
        _w.Network.Messaging.Add(new ConversationHistoryClear
        {
            RequestId = Guid.NewGuid(), ConversationId = _w.Conversation.ConversationId,
            AccountId = _w.Network.Actor.AccountId!.Value, ThroughSequence = message.Sequence, ClearedAt = TestData.T0
        });

        await Expect.Failure(() => Open(attachment.MessageAttachmentId), "ATTACHMENT_NOT_FOUND", 404);

        Assert.Empty(_w.Files.Opened);
    }
}
