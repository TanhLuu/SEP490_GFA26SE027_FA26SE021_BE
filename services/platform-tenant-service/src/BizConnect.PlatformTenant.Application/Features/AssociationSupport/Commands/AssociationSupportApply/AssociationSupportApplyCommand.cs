using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportApply;
public sealed record AssociationSupportApplyCommand(Guid tenant, Guid id, string action, SupportReplyInput input) : IRequest<SupportRequestResponse>;
