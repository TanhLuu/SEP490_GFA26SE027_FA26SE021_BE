using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportApply;
public sealed record CompanySupportApplyCommand(Guid companyId, Guid requestId, string action, SupportReplyInput input) : IRequest<SupportRequestResponse>;
