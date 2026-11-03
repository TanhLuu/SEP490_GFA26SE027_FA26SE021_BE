using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, Route("api/billing/charge-rules"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ChargeRulesController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ChargeRuleView>> Create(ChargeRuleCreate input, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.ChargeRules.Commands.Create.CreateCommand(input), ct);
        return CreatedAtAction(nameof(Get), new { id = result.ChargeRuleId, tenantId = result.TenantId }, result);
    }

    [HttpGet]
    public Task<Page<ChargeRuleView>> List([FromQuery] Guid tenantId, CancellationToken ct, [FromQuery] ChargeType? chargeType = null, [FromQuery] Guid? sourceRefId = null, [FromQuery] ActiveStatus? status = null, [FromQuery] DateTimeOffset? effectiveAt = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new CQRS.ChargeRules.Queries.List.ListQuery(tenantId, chargeType, sourceRefId, status, effectiveAt, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<ChargeRuleView> Get(Guid id, [FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new CQRS.ChargeRules.Queries.Get.GetQuery(tenantId, id), ct);
    [HttpPut("{id:guid}")]
    public Task<ChargeRuleView> Update(Guid id, [FromQuery] Guid tenantId, ChargeRuleUpdate input, CancellationToken ct) => mediator.Send(new CQRS.ChargeRules.Commands.Update.UpdateCommand(tenantId, id, input), ct);
    [HttpPost("{id:guid}/activate")]
    public Task<ChargeRuleView> Activate(Guid id, [FromQuery] Guid tenantId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurationCommand? input, CancellationToken ct) => mediator.Send(new CQRS.ChargeRules.Commands.Activate.ActivateCommand(tenantId, id, true), ct);
    [HttpPost("{id:guid}/deactivate")]
    public Task<ChargeRuleView> Deactivate(Guid id, [FromQuery] Guid tenantId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurationCommand? input, CancellationToken ct) => mediator.Send(new CQRS.ChargeRules.Commands.Deactivate.DeactivateCommand(tenantId, id, false), ct);
}

[ApiController, Authorize, Route("api/billing/payment-channels")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentChannelsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PaymentChannelView> Get(CancellationToken ct) => mediator.Send(new CQRS.PaymentChannels.Queries.Get.GetQuery(), ct);
    [HttpGet("available")]
    public Task<IReadOnlyList<PaymentChannelView>> Available([FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new CQRS.PaymentChannels.Queries.Available.AvailableQuery(tenantId), ct);
}

[ApiController, Authorize, Route("api/billing/tenant-payment-configurations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TenantPaymentConfigurationsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<TenantConfigurationView>> Create(TenantConfigurationCreate input, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.TenantPaymentConfigurations.Commands.Create.CreateCommand(input), ct);
        return CreatedAtAction(nameof(Get), new { id = result.TenantPaymentConfigurationId, tenantId = result.TenantId }, result);
    }

    [HttpGet]
    public Task<Page<TenantConfigurationView>> List([FromQuery] Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new CQRS.TenantPaymentConfigurations.Queries.List.ListQuery(tenantId, status, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<TenantConfigurationView> Get(Guid id, [FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new CQRS.TenantPaymentConfigurations.Queries.Get.GetQuery(tenantId, id), ct);
    [HttpPut("{id:guid}")]
    public Task<TenantConfigurationView> Update(Guid id, [FromQuery] Guid tenantId, TenantConfigurationUpdate input, CancellationToken ct) => mediator.Send(new CQRS.TenantPaymentConfigurations.Commands.Update.UpdateCommand(tenantId, id, input), ct);
    [HttpPost("{id:guid}/activate")]
    public Task<TenantConfigurationView> Activate(Guid id, [FromQuery] Guid tenantId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurationCommand? input, CancellationToken ct) => mediator.Send(new CQRS.TenantPaymentConfigurations.Commands.Activate.ActivateCommand(tenantId, id, true), ct);
    [HttpPost("{id:guid}/deactivate")]
    public Task<TenantConfigurationView> Deactivate(Guid id, [FromQuery] Guid tenantId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurationCommand? input, CancellationToken ct) => mediator.Send(new CQRS.TenantPaymentConfigurations.Commands.Deactivate.DeactivateCommand(tenantId, id, false), ct);
    [HttpPost("{id:guid}/default")]
    public Task<TenantConfigurationView> Default(Guid id, [FromQuery] Guid tenantId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurationCommand? input, CancellationToken ct) => mediator.Send(new CQRS.TenantPaymentConfigurations.Commands.Default.DefaultCommand(tenantId, id), ct);
}
