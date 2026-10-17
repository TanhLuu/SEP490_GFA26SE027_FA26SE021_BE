namespace BizConnect.B2BNetworking.Domain;

public sealed class MessagingRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}
public static class MessagingPolicy
{
    public static readonly IReadOnlySet<string> MessageTypes = new HashSet<string> { "TEXT", "SYSTEM", "FILE" };
    public static readonly IReadOnlySet<string> ConversationStatuses = new HashSet<string> { "ACTIVE", "ARCHIVED", "CLOSED" };
    public static void RequireLive(string conversation, string connection)
    {
        if (conversation != "ACTIVE" || connection != "CONNECTED") throw new MessagingRuleViolation("MESSAGING_RELATIONSHIP_NOT_ACTIVE", true);
    }
    public static void Reply(Guid conversation, Guid? replyConversation)
    {
        if (replyConversation != conversation) throw new MessagingRuleViolation("MESSAGE_REPLY_NOT_VISIBLE");
    }
    public static bool IsUnread(Guid callerCompany, Guid senderCompany, DateTimeOffset? readAt, DateTimeOffset? deletedAt) =>
        callerCompany != senderCompany && readAt is null && deletedAt is null;
}
public sealed class Conversation
{
    private Conversation() { }
    public Guid ConversationId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public Guid CompanyAId { get; private set; }
    public Guid CompanyBId { get; private set; }
    public string Status { get; private set; } = "ACTIVE";
    public DateTimeOffset CreatedAt { get; private set; }
    public static Conversation Open(Connection connection, Guid company, DateTimeOffset now)
    {
        if (!connection.Pair.Contains(company)) throw new MessagingRuleViolation("CONVERSATION_PARTICIPANT_REQUIRED");
        if (connection.Status != "CONNECTED") throw new MessagingRuleViolation("CONNECTION_NOT_CONNECTED", true);
        return new()
        {
            ConversationId = Guid.NewGuid(),
            ConnectionId = connection.ConnectionId,
            CompanyAId = connection.CompanyAId,
            CompanyBId = connection.CompanyBId,
            CreatedAt = now.ToUniversalTime()
        };
    }
    public void Close() => Status = "CLOSED";
    public void Reopen(Connection connection)
    {
        if (connection.ConnectionId != ConnectionId || connection.CompanyAId != CompanyAId || connection.CompanyBId != CompanyBId || connection.Status != "CONNECTED")
            throw new MessagingRuleViolation("CONNECTION_NOT_CONNECTED", true);
        Status = "ACTIVE";
    }
}
public sealed class Message
{
    private Message() { }
    public Guid MessageId { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid SenderAccountId { get; private set; }
    public Guid SenderCompanyId { get; private set; }
    public string MessageType { get; private set; } = "";
    public string? Content { get; private set; }
    public Guid? ReplyToMessageId { get; private set; }
    public DateTimeOffset SentAt { get; private set; }
    public DateTimeOffset? EditedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public static Message Send(Guid conversation, Guid account, Guid company, string type, string? content,
        Guid? reply, int verifiedAttachmentCount, int contentLimit, DateTimeOffset now)
    {
        if (conversation == Guid.Empty || account == Guid.Empty || company == Guid.Empty || reply == Guid.Empty ||
            type is not ("TEXT" or "FILE") || contentLimit < 1 || content?.Length > contentLimit ||
            type == "TEXT" && (string.IsNullOrWhiteSpace(content) || verifiedAttachmentCount != 0) ||
            type == "FILE" && verifiedAttachmentCount < 1 ||
            content?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true)
            throw new MessagingRuleViolation("INVALID_MESSAGE");
        return new()
        {
            MessageId = Guid.NewGuid(),
            ConversationId = conversation,
            SenderAccountId = account,
            SenderCompanyId = company,
            MessageType = type,
            Content = content,
            ReplyToMessageId = reply,
            SentAt = now.ToUniversalTime()
        };
    }
}
public sealed record VerifiedAttachment(string FileName, string ObjectKey, string ContentType, long FileSizeBytes, string ChecksumSha256);
public sealed class MessageAttachment
{
    private MessageAttachment() { }
    public Guid MessageAttachmentId { get; private set; }
    public Guid MessageId { get; private set; }
    public string FileName { get; private set; } = "";
    public string ObjectKey { get; private set; } = "";
    public string ContentType { get; private set; } = "";
    public long FileSizeBytes { get; private set; }
    public string ChecksumSha256 { get; private set; } = "";
    public static MessageAttachment Create(Guid message, VerifiedAttachment file)
    {
        if (message == Guid.Empty || string.IsNullOrWhiteSpace(file.FileName) || file.FileName.Length > 255 ||
            file.FileName.Any(c => char.IsControl(c) || c is '/' or '\\') ||
            string.IsNullOrWhiteSpace(file.ObjectKey) || file.ObjectKey.Length > 500 ||
            file.ObjectKey.Any(char.IsControl) || file.ObjectKey.StartsWith('/') || file.ObjectKey.Contains("..", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(file.ContentType) || file.ContentType.Length > 120 ||
            !System.Text.RegularExpressions.Regex.IsMatch(file.ContentType, "^[a-zA-Z0-9!#$&^_.+-]+/[a-zA-Z0-9!#$&^_.+-]+$") ||
            file.FileSizeBytes <= 0 || file.ChecksumSha256.Length != 64 || !file.ChecksumSha256.All(Uri.IsHexDigit))
            throw new MessagingRuleViolation("INVALID_ATTACHMENT_METADATA");
        return new()
        {
            MessageAttachmentId = Guid.NewGuid(),
            MessageId = message,
            FileName = file.FileName,
            ObjectKey = file.ObjectKey,
            ContentType = file.ContentType,
            FileSizeBytes = file.FileSizeBytes,
            ChecksumSha256 = file.ChecksumSha256.ToLowerInvariant()
        };
    }
}
public sealed class MessageReceipt
{
    private MessageReceipt() { }
    public Guid MessageId { get; private set; }
    public Guid RecipientAccountId { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }
    public static MessageReceipt Create(Guid message, Guid account)
    {
        if (message == Guid.Empty || account == Guid.Empty) throw new MessagingRuleViolation("INVALID_MESSAGE_RECEIPT");
        return new() { MessageId = message, RecipientAccountId = account };
    }
    public void Acknowledge(bool read, DateTimeOffset now)
    {
        DeliveredAt ??= now.ToUniversalTime();
        if (read && ReadAt is null) ReadAt = now < DeliveredAt ? DeliveredAt : now.ToUniversalTime();
    }
}
