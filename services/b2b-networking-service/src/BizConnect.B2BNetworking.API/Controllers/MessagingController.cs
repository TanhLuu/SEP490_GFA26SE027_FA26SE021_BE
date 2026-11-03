using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageDelivered;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageRead;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.SendMessage;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetAttachmentFile;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversation;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversationByConnection;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetMessages;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetUnreadMessageCount;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record SendMessageInput([Required] string MessageType, string? Content = null);
public sealed record ClearConversationHistoryInput(Guid ClientRequestId);
public sealed class SendMessageFilesInput
{
    public string? Content { get; set; }
    public List<IFormFile> Files { get; set; } = [];
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b")]
public sealed class MessagingController(ISender sender) : ControllerBase
{
    [HttpPost("conversations/{conversationId:guid}/clear-history")]
    public Task<ConversationHistoryClearedView> ClearHistory(Guid companyId, Guid conversationId, ClearConversationHistoryInput input, CancellationToken ct) =>
        sender.Send(new ClearConversationHistoryCommand(companyId, conversationId, input.ClientRequestId), ct);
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
        var result = await sender.Send(new SendMessageCommand(companyId, conversationId, input.MessageType, input.Content), ct);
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
    [HttpPost("conversations/{conversationId:guid}/messages/files")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 50 * 1024 * 1024)]
    public async Task<ActionResult<MessageView>> SendFiles(Guid companyId, Guid conversationId,
        [FromForm] SendMessageFilesInput input, CancellationToken ct)
    {
        if (input.Files.Count is < 1 or > 5) throw new RequestFailure(400, "INVALID_MESSAGE_ATTACHMENTS");
        var streams = new List<Stream>();
        try
        {
            var files = input.Files.Select(file =>
            {
                if (file.Length > 10 * 1024 * 1024) throw new RequestFailure(413, "MESSAGE_ATTACHMENT_TOO_LARGE");
                var stream = file.OpenReadStream(); streams.Add(stream);
                return new MessageFileUpload(file.FileName, stream);
            }).ToArray();
            var result = await sender.Send(new SendMessageCommand(companyId, conversationId, "FILE", input.Content, Files: files), ct);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        finally { foreach (var stream in streams) await stream.DisposeAsync(); }
    }

    [HttpGet("attachments/{attachmentId:guid}/content")]
    public async Task<IActionResult> Attachment(Guid companyId, Guid attachmentId, CancellationToken ct)
    {
        var file = await sender.Send(new GetAttachmentFileQuery(companyId, attachmentId), ct);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}
