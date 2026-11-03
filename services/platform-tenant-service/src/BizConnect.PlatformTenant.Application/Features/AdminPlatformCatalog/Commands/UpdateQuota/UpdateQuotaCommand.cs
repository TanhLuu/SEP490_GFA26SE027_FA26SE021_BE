using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateQuota;
public sealed record UpdateQuotaCommand(Guid QuotaId, UpdateQuotaDefinitionRequest Request) : ICommand<QuotaDefinitionResponse>;
