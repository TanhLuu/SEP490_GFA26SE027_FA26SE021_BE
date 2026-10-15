using BizConnect.BillingPayment.Application.Configuration;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/admin/billing/payment-channels/{channelId:guid}/merchant"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformMerchantConfigurationController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MerchantConfigurationView> Get(Guid channelId, CancellationToken ct) =>
        mediator.Send(new GetMerchantConfigurationQuery(channelId, null), ct);
    [HttpPut] public Task<MerchantConfigurationView> Save(Guid channelId, MerchantConfigurationInput input, CancellationToken ct) =>
        mediator.Send(new SaveMerchantConfigurationCommand(channelId, null, input), ct);
    [HttpPost("test")] public Task<MerchantConnectionTestView> Test(Guid channelId, MerchantConnectionTestInput input, CancellationToken ct) =>
        mediator.Send(new TestMerchantConnectionCommand(channelId, null, input.ExpectedVersion), ct);}
[ApiController, Authorize, Route("api/billing/payment-channels/{channelId:guid}/merchant"), RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantMerchantConfigurationController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MerchantConfigurationView> Get(Guid channelId, [FromQuery] Guid tenantId, CancellationToken ct) =>
        mediator.Send(new GetMerchantConfigurationQuery(channelId, tenantId), ct);
    [HttpPut] public Task<MerchantConfigurationView> Save(Guid channelId, [FromQuery] Guid tenantId, MerchantConfigurationInput input, CancellationToken ct) =>
        mediator.Send(new SaveMerchantConfigurationCommand(channelId, tenantId, input), ct);
    [HttpPost("test")] public Task<MerchantConnectionTestView> Test(Guid channelId, [FromQuery] Guid tenantId, MerchantConnectionTestInput input, CancellationToken ct) =>
        mediator.Send(new TestMerchantConnectionCommand(channelId, tenantId, input.ExpectedVersion), ct);
}
