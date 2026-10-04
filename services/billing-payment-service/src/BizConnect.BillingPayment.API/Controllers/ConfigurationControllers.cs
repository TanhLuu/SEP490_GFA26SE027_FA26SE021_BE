using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController,Authorize,Route("api/billing/charge-rules"),RequestSizeLimit(65536)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ChargeRulesController(BillingConfigurationService service) : ControllerBase
{
    [HttpPost] public async Task<ActionResult<ChargeRuleView>> Create(ChargeRuleCreate input,CancellationToken ct)
    { var result=await service.CreateRuleAsync(input,ct);return CreatedAtAction(nameof(Get),new { id=result.ChargeRuleId,tenantId=result.TenantId },result); }
    [HttpGet] public Task<Page<ChargeRuleView>> List([FromQuery]Guid tenantId,CancellationToken ct,[FromQuery]ChargeType? chargeType=null,
        [FromQuery]Guid? sourceRefId=null,[FromQuery]ActiveStatus? status=null,[FromQuery]DateTimeOffset? effectiveAt=null,[FromQuery]int page=1,[FromQuery]int pageSize=20) =>
        service.RulesAsync(tenantId,chargeType,sourceRefId,status,effectiveAt,page,pageSize,ct);
    [HttpGet("{id:guid}")] public Task<ChargeRuleView> Get(Guid id,[FromQuery]Guid tenantId,CancellationToken ct)=>service.GetRuleAsync(tenantId,id,ct);
    [HttpPut("{id:guid}")] public Task<ChargeRuleView> Update(Guid id,[FromQuery]Guid tenantId,ChargeRuleUpdate input,CancellationToken ct)=>service.UpdateRuleAsync(tenantId,id,input,ct);
    [HttpPost("{id:guid}/activate")] public Task<ChargeRuleView> Activate(Guid id,[FromQuery]Guid tenantId,[FromBody(EmptyBodyBehavior=EmptyBodyBehavior.Allow)]ConfigurationCommand? input,CancellationToken ct)=>service.RuleStatusAsync(tenantId,id,true,ct);
    [HttpPost("{id:guid}/deactivate")] public Task<ChargeRuleView> Deactivate(Guid id,[FromQuery]Guid tenantId,[FromBody(EmptyBodyBehavior=EmptyBodyBehavior.Allow)]ConfigurationCommand? input,CancellationToken ct)=>service.RuleStatusAsync(tenantId,id,false,ct);
}
[ApiController,Authorize,Route("api/billing/payment-channels")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PaymentChannelsController(BillingConfigurationService service) : ControllerBase
{
    [HttpGet] public Task<PaymentChannelView> Get(CancellationToken ct)=>service.ChannelAsync(ct);
}
[ApiController,Authorize,Route("api/billing/tenant-payment-configurations"),RequestSizeLimit(65536)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class TenantPaymentConfigurationsController(BillingConfigurationService service) : ControllerBase
{
    [HttpPost] public async Task<ActionResult<TenantConfigurationView>> Create(TenantConfigurationCreate input,CancellationToken ct)
    { var result=await service.CreateConfigurationAsync(input,ct);return CreatedAtAction(nameof(Get),new { id=result.TenantPaymentConfigurationId,tenantId=result.TenantId },result); }
    [HttpGet] public Task<Page<TenantConfigurationView>> List([FromQuery]Guid tenantId,CancellationToken ct,[FromQuery]ActiveStatus? status=null,[FromQuery]int page=1,[FromQuery]int pageSize=20)=>service.ConfigurationsAsync(tenantId,status,page,pageSize,ct);
    [HttpGet("{id:guid}")] public Task<TenantConfigurationView> Get(Guid id,[FromQuery]Guid tenantId,CancellationToken ct)=>service.GetConfigurationAsync(tenantId,id,ct);
    [HttpPut("{id:guid}")] public Task<TenantConfigurationView> Update(Guid id,[FromQuery]Guid tenantId,TenantConfigurationUpdate input,CancellationToken ct)=>service.UpdateConfigurationAsync(tenantId,id,input,ct);
    [HttpPost("{id:guid}/activate")] public Task<TenantConfigurationView> Activate(Guid id,[FromQuery]Guid tenantId,[FromBody(EmptyBodyBehavior=EmptyBodyBehavior.Allow)]ConfigurationCommand? input,CancellationToken ct)=>service.ConfigurationStatusAsync(tenantId,id,true,ct);
    [HttpPost("{id:guid}/deactivate")] public Task<TenantConfigurationView> Deactivate(Guid id,[FromQuery]Guid tenantId,[FromBody(EmptyBodyBehavior=EmptyBodyBehavior.Allow)]ConfigurationCommand? input,CancellationToken ct)=>service.ConfigurationStatusAsync(tenantId,id,false,ct);
    [HttpPost("{id:guid}/default")] public Task<TenantConfigurationView> Default(Guid id,[FromQuery]Guid tenantId,[FromBody(EmptyBodyBehavior=EmptyBodyBehavior.Allow)]ConfigurationCommand? input,CancellationToken ct)=>service.DefaultAsync(tenantId,id,ct);
}