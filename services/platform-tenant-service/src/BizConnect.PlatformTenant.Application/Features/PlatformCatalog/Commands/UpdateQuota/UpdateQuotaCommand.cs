using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateQuota;
public sealed record UpdateQuotaCommand(Guid QuotaId, UpdateQuotaDefinitionRequest Request) : ICommand<QuotaDefinitionResponse>;
