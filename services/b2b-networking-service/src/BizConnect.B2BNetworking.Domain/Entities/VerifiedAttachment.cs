
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed record VerifiedAttachment(string FileName, string ObjectKey, string ContentType, long FileSizeBytes, string ChecksumSha256);
