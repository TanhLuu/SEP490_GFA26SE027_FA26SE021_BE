namespace BizConnect.B2BNetworking.Domain;

public sealed class MessagingRuleViolation(string code, bool conflict = false) : Exception(code)
{
    public bool Conflict { get; } = conflict;
}
public static class MessagingPolicy
{
    public static void RequireLive(ConversationStatus conversation, ConnectionStatus connection)
    {
        if (conversation != ConversationStatus.ACTIVE || connection != ConnectionStatus.CONNECTED)
            throw new MessagingRuleViolation("MESSAGING_RELATIONSHIP_NOT_ACTIVE", true);
    }
    public static bool IsUnread(Guid callerCompany, Guid senderCompany, DateTimeOffset? readAt) =>
        callerCompany != senderCompany && readAt is null;
}
public sealed class Conversation
{
    private Conversation() { }
    public Guid ConversationId { get; private set; }
    public Guid ConnectionId { get; private set; }
    public Guid CompanyAId { get; private set; }
    public Guid CompanyBId { get; private set; }
    public ConversationStatus Status { get; private set; } = ConversationStatus.ACTIVE;
    public DateTimeOffset CreatedAt { get; private set; }
    public static Conversation Open(Connection connection, Guid company, DateTimeOffset now)
    {
        if (!connection.Pair.Contains(company)) throw new MessagingRuleViolation("CONVERSATION_PARTICIPANT_REQUIRED");
        if (connection.Status != ConnectionStatus.CONNECTED) throw new MessagingRuleViolation("CONNECTION_NOT_CONNECTED", true);
        return new()
        {
            ConversationId = Guid.NewGuid(),
            ConnectionId = connection.ConnectionId,
            CompanyAId = connection.CompanyAId,
            CompanyBId = connection.CompanyBId,
            CreatedAt = now.ToUniversalTime()
        };
    }
    public void Close() => Status = ConversationStatus.CLOSED;
    public void Reopen(Connection connection)
    {
        if (connection.ConnectionId != ConnectionId || connection.CompanyAId != CompanyAId || connection.CompanyBId != CompanyBId || connection.Status != ConnectionStatus.CONNECTED)
            throw new MessagingRuleViolation("CONNECTION_NOT_CONNECTED", true);
        Status = ConversationStatus.ACTIVE;
    }
}
public sealed class Message
{
    private Message() { }
    public Guid MessageId { get; private set; }
    public long Sequence { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid SenderAccountId { get; private set; }
    public Guid SenderCompanyId { get; private set; }
    public MessageType MessageType { get; private set; }
    public string? Content { get; private set; }
    public DateTimeOffset SentAt { get; private set; }
    public static Message Send(Guid conversation, Guid account, Guid company, string type, string? content,
        int verifiedAttachmentCount, int contentLimit, DateTimeOffset now)
    {
        if (conversation == Guid.Empty || account == Guid.Empty || company == Guid.Empty ||
            !DomainEnum.TryParse<MessageType>(type, out var messageType) || messageType is not (MessageType.TEXT or MessageType.FILE) ||
            contentLimit < 1 || content?.Length > contentLimit ||
            messageType == MessageType.TEXT && (string.IsNullOrWhiteSpace(content) || verifiedAttachmentCount != 0) ||
            messageType == MessageType.FILE && verifiedAttachmentCount < 1 ||
            content?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true)
            throw new MessagingRuleViolation("INVALID_MESSAGE");
        return new()
        {
            MessageId = Guid.NewGuid(),
            ConversationId = conversation,
            SenderAccountId = account,
            SenderCompanyId = company,
            MessageType = messageType,
            Content = content,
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
