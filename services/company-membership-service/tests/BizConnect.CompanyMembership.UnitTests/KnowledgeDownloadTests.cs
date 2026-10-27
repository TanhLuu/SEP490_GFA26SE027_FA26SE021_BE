using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class KnowledgeDownloadTests
{
    private sealed class Client : IAiKnowledgeClient
    {
        public byte[]? Received;
        public bool Fail;
        public async Task<KnowledgeIngestResult> UploadAsync(Guid t, Guid d, int v, string title, string filename, string type, Stream stream, CancellationToken ct)
        {
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy, ct); Received = copy.ToArray();
            if (Fail) throw new BusinessException(422, "AI_DOCUMENT_TEXT_NOT_FOUND");
            return new(20, 1, Path.GetExtension(filename));
        }
        public Task SetActiveAsync(Guid t, Guid d, int v, bool active, CancellationToken ct) => Task.CompletedTask;
        public Task PurgeAsync(Guid t, Guid d, CancellationToken ct) => Task.CompletedTask;
    }
    private static AssociationKnowledgeService Service(MembershipBenefitTests.Store store, Client client) =>
        new(store, new MembershipBenefitTests.Actor(), client, new(4096, 2, [".txt", ".docx"], 100, TimeSpan.FromMinutes(3), 15), TimeProvider.System);

    [Theory]
    [InlineData("Nội quy hiệp hội.txt", "text/plain")]
    [InlineData("Quy chế hội viên.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public async Task DownloadPreservesExactBytesAndFileNameWithoutSerializingContentInMetadata(string name, string mime)
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var service = Service(store, client); var tenant = Guid.NewGuid();
        // Includes binary zeroes and non-UTF8 bytes: downloading must not decode or re-encode.
        byte[] bytes = [0xff, 0xfe, 0, 1, 80, 75, 3, 4, 0, 255];
        using var input = new MemoryStream(bytes);
        var document = await service.UploadAsync(tenant, null, null, "Demo", name, "application/octet-stream", bytes.Length, input, default);
        var download = await service.DownloadAsync(tenant, document.DocumentId, default);
        Assert.Equal(bytes, client.Received); Assert.Equal(bytes, download.Content);
        Assert.Equal(name, download.FileName); Assert.Equal(mime, download.ContentType);
        Assert.True(document.HasOriginalFile);
        Assert.True(Assert.Single(await service.DocumentsAsync(tenant, default)).HasOriginalFile);
        Assert.DoesNotContain(nameof(AssociationKnowledgeDocument.OriginalFileContent), JsonSerializer.Serialize(document));
        Assert.DoesNotContain(Convert.ToBase64String(bytes), JsonSerializer.Serialize(await service.DocumentsAsync(tenant, default)));
        await service.SetActiveAsync(tenant, document.DocumentId, document.Version, false, default);
        Assert.Equal(bytes, (await service.DownloadAsync(tenant, document.DocumentId, default)).Content);
    }

    [Fact]
    public async Task ReplacementDownloadsTheCurrentFileAndItsCurrentFormat()
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var service = Service(store, client); var tenant = Guid.NewGuid();
        using var first = new MemoryStream(Encoding.UTF8.GetBytes("Bản đầu"));
        var doc = await service.UploadAsync(tenant, null, null, "Demo", "old.txt", "text/plain", first.Length, first, default);
        byte[] next = [80, 75, 3, 4, 0, 255]; using var second = new MemoryStream(next);
        await service.UploadAsync(tenant, doc.DocumentId, doc.Version, "Demo mới", "new.docx", "application/octet-stream", second.Length, second, default);
        var file = await service.DownloadAsync(tenant, doc.DocumentId, default);
        Assert.Equal("new.docx", file.FileName); Assert.Equal(next, file.Content);
        Assert.Equal(2, doc.SourceVersion);
    }

    [Fact]
    public async Task LegacyAndForeignDocumentsDoNotReturnInventedOrOtherTenantFiles()
    {
        var store = new MembershipBenefitTests.Store(); var service = Service(store, new()); var tenant = Guid.NewGuid();
        var legacy = new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, OriginalFileName = "legacy.docx", Status = KnowledgeDocumentStatus.ACTIVE };
        store.Rows.Add(legacy);
        Assert.False(Assert.Single(await service.DocumentsAsync(tenant, default)).HasOriginalFile);
        Assert.Equal("KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadAsync(tenant, legacy.DocumentId, default))).Code);
        legacy.OriginalFileContent = [1, 2];
        Assert.Equal(404, (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadAsync(Guid.NewGuid(), legacy.DocumentId, default))).Status);
    }

    [Theory]
    [InlineData(2, 1, 400)]
    [InlineData(4097, 1, 413)]
    public async Task ActualStreamLimitsAreCheckedBeforeSavingMetadata(int actual, int declared, int status)
    {
        var store = new MembershipBenefitTests.Store(); var client = new Client(); var service = Service(store, client);
        using var stream = new MemoryStream(new byte[actual]);
        Assert.Equal(status, (await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(Guid.NewGuid(), null, null, "Demo", "file.txt", "text/plain", declared, stream, default))).Status);
        Assert.Empty(store.Rows); Assert.Null(client.Received);
    }

    [Fact]
    public async Task FailedAiProcessingStillAllowsTheUploaderToRecoverTheirOriginalFile()
    {
        var store = new MembershipBenefitTests.Store(); var service = Service(store, new Client { Fail = true }); var tenant = Guid.NewGuid();
        byte[] bytes = [1, 2, 3]; using var stream = new MemoryStream(bytes);
        await Assert.ThrowsAsync<BusinessException>(() => service.UploadAsync(tenant, null, null, "Demo", "file.txt", "text/plain", bytes.Length, stream, default));
        var row = Assert.Single(store.Rows.OfType<AssociationKnowledgeDocument>());
        Assert.Equal(KnowledgeDocumentStatus.FAILED, row.Status); Assert.Equal(bytes, (await service.DownloadAsync(tenant, row.DocumentId, default)).Content);
    }
}
