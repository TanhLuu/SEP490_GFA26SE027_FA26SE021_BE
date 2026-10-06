using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreateQuota;

public sealed record CreateQuotaCommand(
    CreateQuotaDefinitionRequest Request) : ICommand<QuotaDefinitionResponse>;
