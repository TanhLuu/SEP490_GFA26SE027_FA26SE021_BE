using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class DocumentStorageTests
{
    private sealed class Environment(string root, string name = "Development") : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "DocumentTests";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    [Fact]
    public async Task Binary_store_is_scoped_bounded_generated_and_checksum_verified_without_database_bytes()
    {
        var root = Path.Combine(Path.GetTempPath(), "bizconnect-document-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new DevelopmentDocumentStorage(new ConfigurationBuilder().Build(), new Environment(root));
            var id = Guid.NewGuid(); var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder(); builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4); var bytes = builder.Build();
            var saved = await store.PutAsync("registration", id, new MemoryStream(bytes), "application/pdf", default);
            Assert.StartsWith($"registration-{id:N}-", saved.ObjectKey); Assert.Equal(64, saved.ChecksumSha256.Length);
            var read = await store.ReadAsync("registration", id, saved.ObjectKey, saved.ChecksumSha256, "../legal.pdf", default);
            Assert.Equal(bytes, read.Bytes); Assert.Equal("legal.pdf", read.FileName);
            Assert.Equal("INVALID_DOCUMENT_OBJECT_KEY", (await Assert.ThrowsAsync<BusinessException>(() => store.ReadAsync("registration", Guid.NewGuid(), saved.ObjectKey, saved.ChecksumSha256, "legal.pdf", default))).Code);
            Assert.Equal("INVALID_DOCUMENT_OBJECT_KEY", (await Assert.ThrowsAsync<BusinessException>(() => store.ReadAsync("registration", id, "../secret", saved.ChecksumSha256, "legal.pdf", default))).Code);
            Assert.Equal("DOCUMENT_CHECKSUM_MISMATCH", (await Assert.ThrowsAsync<BusinessException>(() => store.ReadAsync("registration", id, saved.ObjectKey, new string('0',64), "legal.pdf", default))).Code);
            await Assert.ThrowsAsync<BusinessException>(() => store.PutAsync("registration", id, new MemoryStream("<html>"u8.ToArray()), "application/pdf", default));
            await Assert.ThrowsAsync<BusinessException>(() => store.PutAsync("registration", id, new MemoryStream(new byte[DevelopmentDocumentStorage.MaximumBytes + 1]), "application/pdf", default));
            await store.DeleteAsync("registration", id, saved.ObjectKey, default);
            Assert.Equal("DOCUMENT_BINARY_MISSING", (await Assert.ThrowsAsync<BusinessException>(() => store.ReadAsync("registration", id, saved.ObjectKey, saved.ChecksumSha256, "legal.pdf", default))).Code);
            var production = new DevelopmentDocumentStorage(new ConfigurationBuilder().Build(), new Environment(root, "Production"));
            Assert.Equal("DOCUMENT_STORAGE_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(() => production.PutAsync("registration", id, new MemoryStream(bytes), "application/pdf", default))).Code);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
