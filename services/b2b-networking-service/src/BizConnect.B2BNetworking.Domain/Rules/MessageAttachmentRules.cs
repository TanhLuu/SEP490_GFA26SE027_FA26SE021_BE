using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MessageAttachmentRules
{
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
