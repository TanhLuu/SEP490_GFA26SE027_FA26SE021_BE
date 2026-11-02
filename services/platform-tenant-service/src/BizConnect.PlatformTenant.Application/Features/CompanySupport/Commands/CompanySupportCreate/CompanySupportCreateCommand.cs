using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportCreate;
public sealed record CompanySupportCreateCommand(Guid companyId, CreateSupportRequest request) : IRequest<SupportRequestResponse>;
