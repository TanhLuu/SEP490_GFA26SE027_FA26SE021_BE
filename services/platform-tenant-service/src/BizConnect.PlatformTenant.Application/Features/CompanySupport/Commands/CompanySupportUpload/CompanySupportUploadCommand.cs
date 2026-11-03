using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportUpload;
public sealed record CompanySupportUploadCommand(Guid companyId, Guid requestId, string name, string mediaType, byte[] content) : IRequest<SupportAttachmentView>;
