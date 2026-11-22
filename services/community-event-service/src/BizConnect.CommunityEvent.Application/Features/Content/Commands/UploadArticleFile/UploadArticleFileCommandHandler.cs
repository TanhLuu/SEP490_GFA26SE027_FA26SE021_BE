using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.UploadArticleFile;
/// <summary>Stores a draft attachment after checking its real file signature, not only the declared type.</summary>
public sealed class UploadArticleFileCommandHandler(IArticleFileStore articleFiles, ICommunityUnitOfWork unit, ICommunityAccessAuthorizer access, TimeProvider clock, ICurrentActor actor) : IRequestHandler<UploadArticleFileCommand, ArticleFileView>
{
    public async Task<ArticleFileView> Handle(UploadArticleFileCommand request, CancellationToken ct)
    {
        var(tenant, mediaType, bytes) = (request.Tenant, request.MediaType, request.Content);
        access.EnsureTenantPermission(tenant, CommunityPermissions.CONTENT_MANAGE);
        var name = Path.GetFileName(request.FileName.Replace('\\', '/'));
        if (name.Length is < 1 or > 200 || name.Any(char.IsControl) || bytes.Length is < 4 or > 10485760)
            throw new ArgumentException("Invalid file name or file exceeds 10 MiB.");
        var ext = Path.GetExtension(name).ToLowerInvariant();
        var valid = mediaType switch
        {
            "image/png" => ext == ".png" && bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => ext is ".jpg" or ".jpeg" && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
            "image/webp" => ext == ".webp" && bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            "application/pdf" => ext == ".pdf" && bytes.AsSpan(0, 4).SequenceEqual("%PDF"u8),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ext == ".docx" && ArticleFileValidation.SafeDocument(bytes, "word/document.xml"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ext == ".xlsx" && ArticleFileValidation.SafeDocument(bytes, "xl/workbook.xml"),
            _ => false
        };
        if (!valid || mediaType.StartsWith("image/") && !ArticleFileValidation.SafeImage(bytes, mediaType))
            throw new ArgumentException("Supported files: PNG, JPEG, WebP, PDF, DOCX, XLSX; images up to 8000 pixels per side and 32 megapixels.");
        if (await articleFiles.PendingFilesAsync(tenant, ContentRules.ConsumerAccount(actor), DateTimeOffset.UtcNow.AddDays(-1), ct) >= 50)
            throw new ArgumentException("Too many unused uploads; save your article before uploading more.");
        var file = new ArticleFile
        {
            FileId = Guid.NewGuid(),
            TenantId = tenant,
            UploadedByAccountId = ContentRules.ConsumerAccount(actor),
            FileName = name,
            ContentType = mediaType,
            CreatedAt = clock.GetUtcNow()
        };
        await articleFiles.AddFileAsync(file, bytes, ct);
        await unit.SaveChangesAsync(ct);
        return new(file.FileId, name, mediaType, bytes.Length, mediaType.StartsWith("image/") ? ArticleMediaType.IMAGE : ArticleMediaType.FILE);
    }
}
