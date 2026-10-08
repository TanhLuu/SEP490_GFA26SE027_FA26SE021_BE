using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record SendMessageInput([Required] string MessageType, string? Content = null,
    Guid? ReplyToMessageId = null, IReadOnlyList<Guid>? UploadIds = null);
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b")]
public sealed class MessagingController(ISender sender) : ControllerBase
{
    [HttpPost("connections/{connectionId:guid}/conversation")]
    public Task<ConversationView> Open(Guid companyId, Guid connectionId, CancellationToken ct) =>
        sender.Send(new OpenConversationCommand(companyId, connectionId), ct);
    [HttpGet("connections/{connectionId:guid}/conversation")]
    public Task<ConversationView> ByConnection(Guid companyId, Guid connectionId, CancellationToken ct) =>
        sender.Send(new GetConversationByConnectionQuery(companyId, connectionId), ct);
    [HttpGet("conversations/{conversationId:guid}")]
    public Task<ConversationView> Get(Guid companyId, Guid conversationId, CancellationToken ct) =>
        sender.Send(new GetConversationQuery(companyId, conversationId), ct);
    [HttpGet("conversations/{conversationId:guid}/messages")]
    public Task<PagedResult<MessageView>> Messages(Guid companyId, Guid conversationId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetMessagesQuery(companyId, conversationId, page, pageSize), ct);
    [HttpPost("conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<MessageView>> Send(Guid companyId, Guid conversationId, SendMessageInput input, CancellationToken ct)
    {
        var result = await sender.Send(new SendMessageCommand(companyId, conversationId, input.MessageType, input.Content, input.ReplyToMessageId, input.UploadIds), ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
    [HttpPost("conversations/{conversationId:guid}/messages/{messageId:guid}/delivered")]
    public Task<ReceiptView> Delivered(Guid companyId, Guid conversationId, Guid messageId, CancellationToken ct) =>
        sender.Send(new MarkMessageDeliveredCommand(companyId, conversationId, messageId), ct);
    [HttpPost("conversations/{conversationId:guid}/messages/{messageId:guid}/read")]
    public Task<ReceiptView> Read(Guid companyId, Guid conversationId, Guid messageId, CancellationToken ct) =>
        sender.Send(new MarkMessageReadCommand(companyId, conversationId, messageId), ct);
    [HttpGet("messages/unread-count")]
    public Task<UnreadCountView> Unread(Guid companyId, CancellationToken ct) => sender.Send(new GetUnreadMessageCountQuery(companyId), ct);
    [HttpGet("attachments/{attachmentId:guid}/access")]
    public Task<AttachmentAccess> Attachment(Guid companyId, Guid attachmentId, CancellationToken ct) =>
        sender.Send(new GetAttachmentAccessQuery(companyId, attachmentId), ct);
}

