using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Registrations;

/// <summary>API shape of <see cref="BusinessRegistrationDocument"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record BusinessRegistrationDocumentView(Guid DocumentId, Guid RegistrationId, string DocumentType, string FileName, string ObjectKey, string ContentType, string ChecksumSha256, DateTimeOffset UploadedAt)
{
    public static BusinessRegistrationDocumentView From(BusinessRegistrationDocument x) => new(x.DocumentId, x.RegistrationId, x.DocumentType, x.FileName, x.ObjectKey, x.ContentType, x.ChecksumSha256, x.UploadedAt);
}
