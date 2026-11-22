using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetAttachmentFile;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries.GetAttachmentFile;

public sealed class GetAttachmentFileQueryHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<AttachmentFile> Open(Guid attachment, Guid? company = null) =>
        new GetAttachmentFileQueryHandler(_w.Network.Actor, _w.Network.Messaging, _w.Files).Handle(new(company ?? _w.Network.A, attachment), default);

    [Fact]
    public async Task ParticipantDownloadsAttachment()
    {
        var file = MessageAttachmentRules.Create(_w.Sent(_w.Network.B).MessageId,
            new VerifiedAttachment("bao-gia.pdf", "messages/a1", "application/pdf", 3, new string('a', 64)));
        _w.Network.Messaging.Attachments.Add(file);

        var download = await Open(file.MessageAttachmentId);

        Assert.Equal(("bao-gia.pdf", "application/pdf", 3L), (download.FileName, download.ContentType, download.Content.Length));
    }

    [Fact]
    public Task UnknownAttachmentIsNotFound() => Expect.Failure(() => Open(Guid.NewGuid()), "ATTACHMENT_NOT_FOUND");

    [Fact]
    public Task OtherCompanyIsRefused() => Expect.Failure(() => Open(Guid.NewGuid(), _w.Network.B), "PRIVATE_MESSAGE_COMPANY_OWNER_REQUIRED");
}
