using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateQuota;
public sealed record CreateQuotaCommand(CreateQuotaDefinitionRequest Request) : ICommand<QuotaDefinitionResponse>;
