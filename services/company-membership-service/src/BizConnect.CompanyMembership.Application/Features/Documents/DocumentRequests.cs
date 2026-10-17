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
public sealed record DownloadApprovedBusinessDocument(Guid Id, Guid DocumentId, Guid? TenantId) : IRequest<DocumentDownload>;
public sealed class DownloadApprovedBusinessDocumentHandler(MembershipApplicationService service) : IRequestHandler<DownloadApprovedBusinessDocument, DocumentDownload>
{ public Task<DocumentDownload> Handle(DownloadApprovedBusinessDocument r, CancellationToken ct) => service.DownloadApprovedBusinessAsync(r.Id, r.DocumentId, r.TenantId, ct); }
public sealed record DeleteRegistrationDocument(Guid Id, Guid DocumentId, VersionCommand Input) : IRequest;
public sealed class DeleteRegistrationDocumentHandler(RegistrationService service) : IRequestHandler<DeleteRegistrationDocument>
{ public Task Handle(DeleteRegistrationDocument r, CancellationToken ct) => service.DeleteDocumentAsync(r.Id, r.DocumentId, r.Input, ct); }
