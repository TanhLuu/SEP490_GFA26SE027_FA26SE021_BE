using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;
namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record UploadRegistrationDocument(Guid Id, long? Version, string Type, string Name, string ContentType, Stream Content) : IRequest<BusinessRegistrationDocument>;
public sealed class UploadRegistrationDocumentHandler(RegistrationService service) : IRequestHandler<UploadRegistrationDocument, BusinessRegistrationDocument>
{ public Task<BusinessRegistrationDocument> Handle(UploadRegistrationDocument r, CancellationToken ct) => service.UploadAsync(r.Id, r.Version, r.Type, r.Name, r.ContentType, r.Content, ct); }
public sealed record DownloadRegistrationDocument(Guid Id, Guid DocumentId, bool Admin) : IRequest<DocumentDownload>;
public sealed class DownloadRegistrationDocumentHandler(RegistrationService service) : IRequestHandler<DownloadRegistrationDocument, DocumentDownload>
{ public Task<DocumentDownload> Handle(DownloadRegistrationDocument r, CancellationToken ct) => service.DownloadAsync(r.Id, r.DocumentId, r.Admin, ct); }
public sealed record UploadMembershipDocument(Guid Id, Guid? DocumentId, long? Version, Guid? RequirementId, string Type, string Name, string ContentType, Stream Content) : IRequest<MembershipApplicationDocument>;
public sealed class UploadMembershipDocumentHandler(MembershipApplicationService service) : IRequestHandler<UploadMembershipDocument, MembershipApplicationDocument>
{ public Task<MembershipApplicationDocument> Handle(UploadMembershipDocument r, CancellationToken ct) => service.UploadAsync(r.Id, r.DocumentId, r.Version, r.RequirementId, r.Type, r.Name, r.ContentType, r.Content, ct); }
public sealed record DownloadMembershipDocument(Guid Id, Guid DocumentId, Guid? TenantId) : IRequest<DocumentDownload>;
public sealed class DownloadMembershipDocumentHandler(MembershipApplicationService service) : IRequestHandler<DownloadMembershipDocument, DocumentDownload>
{ public Task<DocumentDownload> Handle(DownloadMembershipDocument r, CancellationToken ct) => service.DownloadAsync(r.Id, r.DocumentId, r.TenantId, ct); }
