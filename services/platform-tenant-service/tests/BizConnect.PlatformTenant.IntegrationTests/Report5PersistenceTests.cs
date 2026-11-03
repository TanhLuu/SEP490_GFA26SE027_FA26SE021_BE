using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;
public sealed partial class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-PLATFORM-001: Persisted support request rejects duplicate reply identity without creating a second message")]
    public async Task Support_reply_unique_per_request_and_author()
    {
        var now = DateTimeOffset.UtcNow;
        var account = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), account, "Kiểm thử", "Nội dung hỗ trợ", now);
        var clientId = Guid.NewGuid();
        SupportMessage Message() => new()
        {
            MessageId = Guid.NewGuid(),
            SupportRequestId = request.SupportRequestId,
            AuthorAccountId = account,
            AuthorRole = SupportAuthorRole.BUSINESS,
            Kind = SupportMessageKind.REPLY,
            Body = "Tin hỗ trợ",
            ClientRequestId = clientId,
            InputHash = new string ('a', 64),
            CreatedAt = now
        };
        await using (var db = fixture.Open())
        {
            db.AddRange(request, Message());
            await db.SaveChangesAsync();
        }

        await using var duplicate = fixture.Open();
        duplicate.Add(Message());
        await Report5Fixture.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        await using var read = fixture.Open();
        Assert.Equal(1, await read.SupportMessages.CountAsync(x => x.SupportRequestId == request.SupportRequestId));
    }

    [Fact(DisplayName = "IT-PLATFORM-002: Support attachment foreign key prevents orphan images")]
    public async Task Attachment_cannot_reference_missing_request()
    {
        await using var db = fixture.Open();
        db.SupportAttachments.Add(new() { AttachmentId = Guid.NewGuid(), SupportRequestId = Guid.NewGuid(), UploadedByAccountId = Guid.NewGuid(), FileName = "test.png", ContentType = "image/png", ObjectKey = "support/test.png", ChecksumSha256 = new string ('a', 64), Size = 20, CreatedAt = DateTimeOffset.UtcNow });
        await Report5Fixture.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact(DisplayName = "IT-PLATFORM-003: Anonymous requests cannot read SA support")]
    public async Task Api_protects_admin_support()
    {
        await using var api = fixture.Api();
        await api.AssertAnonymousDenied("/api/admin/support-requests/page");
    }
}
