using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class PrivateMessageAttachmentTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj << /Type /Catalog >> endobj\n%%EOF");
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNwO7IQAAL/AazP9T/tAAAAAElFTkSuQmCC");

    [Fact]
    public void FilePolicyRequiresAnAllowedExtensionAndMatchingStructure()
    {
        Assert.Equal("application/pdf", MessageAttachmentPolicy.ContentType("Báo giá.PDF", Pdf));
        Assert.Equal("image/png", MessageAttachmentPolicy.ContentType("photo.png", Png));
        Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", MessageAttachmentPolicy.ContentType("quote.docx", Docx()));
        Assert.Throws<RequestFailure>(() => MessageAttachmentPolicy.ContentType("macro.docx", Docx(macros: true)));
        var doc = new byte[1024];
        new byte[] { 208, 207, 17, 224, 161, 177, 26, 225 }.CopyTo(doc, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(doc.AsSpan(30, 2), 9);
        var name = Encoding.Unicode.GetBytes("WordDocument\0"); name.CopyTo(doc, 512);
        BinaryPrimitives.WriteUInt16LittleEndian(doc.AsSpan(512 + 64, 2), (ushort)name.Length); doc[512 + 66] = 2;
        Assert.Equal("application/msword", MessageAttachmentPolicy.ContentType("quote.doc", doc));
        Assert.Throws<RequestFailure>(() => MessageAttachmentPolicy.ContentType("sheet.doc", new byte[1024]));
        foreach (var nameToReject in new[] { "file.exe", "sheet.xlsx", "bundle.zip", "photo.svg", "macro.docm" })
            Assert.Equal("MESSAGE_ATTACHMENT_TYPE_NOT_ALLOWED", Assert.Throws<RequestFailure>(() => MessageAttachmentPolicy.ContentType(nameToReject, Pdf)).Code);
        foreach (var nameToReject in new[] { "fake.png", "fake.jpg", "fake.webp", "fake.doc", "fake.docx" })
            Assert.Equal("MESSAGE_ATTACHMENT_CONTENT_INVALID", Assert.Throws<RequestFailure>(() => MessageAttachmentPolicy.ContentType(nameToReject, Pdf)).Code);
    }

    [Fact]
    public async Task StorageKeepsBytesPrivateChecksIntegrityAndRejectsTraversalAndOversize()
    {
        var root = Path.Combine(Path.GetTempPath(), "BizConnect.MessageTests", Guid.NewGuid().ToString("N"));
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Messaging:AttachmentStoragePath"] = root }).Build();
        var limits = new MessagingLimits();
        var store = new PrivateMessageAttachmentStore(settings, new Environment(), limits, NullLogger<PrivateMessageAttachmentStore>.Instance);
        var file = await store.SaveAsync(new("quote.pdf", new MemoryStream(Pdf)), default);
        try
        {
            Assert.Equal("application/pdf", file.ContentType);
            Assert.True(Guid.TryParseExact(file.ObjectKey, "N", out _));
            await using (var data = await store.OpenAsync(file, default))
            {
                using var memory = new MemoryStream(); await data.CopyToAsync(memory); Assert.Equal(Pdf, memory.ToArray());
            }
            var traversal = await Assert.ThrowsAsync<RequestFailure>(() => store.OpenAsync(file with { ObjectKey = "../secret" }, default));
            Assert.Equal(404, traversal.Status);
            limits.MaxAttachmentBytes = 10;
            Assert.Equal(413, (await Assert.ThrowsAsync<RequestFailure>(() => store.SaveAsync(new("large.pdf", new MemoryStream(Pdf)), default))).Status);
            limits.MaxAttachmentBytes = 10 * 1024 * 1024;
            Assert.Single(Directory.GetFiles(root));
            await File.WriteAllBytesAsync(Path.Combine(root, file.ObjectKey + ".bin"), new byte[Pdf.Length]);
            Assert.Equal(503, (await Assert.ThrowsAsync<RequestFailure>(() => store.OpenAsync(file, default))).Status);
        }
        finally
        {
            await store.DeleteAsync(file);
            Directory.Delete(root, recursive: false);
        }
    }

    private static byte[] Docx(bool macros = false)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("[Content_Types].xml").Open()))
                writer.Write("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            using (var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open())) writer.Write("<document/>");
            if (macros) zip.CreateEntry("word/vbaProject.bin");
        }
        return buffer.ToArray();
    }

    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
