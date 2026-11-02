using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.ComponentModel.DataAnnotations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;

namespace BizConnect.PlatformTenant.API.Support;
public sealed class SupportCreateForm
{
    [Required, StringLength(200)]
    public string Subject { get; set; } = "";

    [Required, StringLength(8000)]
    public string Description { get; set; } = "";
    public Guid? RecipientTenantId { get; set; }
    public List<IFormFile> Files { get; set; } = [];

    public async Task<CreateSupportRequest> ToRequestAsync(CancellationToken ct)
    {
        if (Files.Count > SupportFiles.MaxFiles)
            throw new ApplicationValidationException("Each request accepts at most 3 files.");
        var files = new List<SupportAttachmentFile>();
        foreach (var file in Files)
        {
            if (file.Length is < 12 or > SupportFiles.MaxBytes)
                throw new ApplicationValidationException("File must be at most 2 MB.");
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream, ct);
            files.Add(SupportFiles.Normalize(new(file.FileName, file.ContentType, stream.ToArray())));
        }

        return new(Subject, Description, RecipientTenantId)
        {
            Files = files
        };
    }
}
