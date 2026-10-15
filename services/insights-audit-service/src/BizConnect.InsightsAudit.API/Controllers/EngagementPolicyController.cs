using BizConnect.InsightsAudit.Application;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.InsightsAudit.API.Controllers;
/// <summary>Platform engagement catalog and default scoring policy (Super Admin).</summary>
[ApiController,Authorize,Route("api/admin/insights")]
public sealed class PlatformEngagementPolicyController(ISender mediator):ControllerBase
{
    [HttpGet("engagement-signals")]
    public Task<IReadOnlyList<SignalDefinitionView>> Signals(CancellationToken ct)=>mediator.Send(new GetSignalDefinitions(),ct);
    [HttpPut("engagement-signals/{code}")]
    public Task<SignalDefinitionView> Update(string code,SignalDefinitionInput input,CancellationToken ct)=>mediator.Send(new SaveSignalDefinition(code,input),ct);
    [HttpGet("engagement-policy")]
    public Task<EngagementPolicyView> Policy(CancellationToken ct)=>mediator.Send(new GetEngagementPolicy(null),ct);
    [HttpPut("engagement-policy")]
    public Task<EngagementPolicyView> Save(EngagementPolicyInput input,CancellationToken ct)=>mediator.Send(new SaveEngagementPolicy(null,input),ct);
}
/// <summary>An association's own scoring policy; without an override the platform default applies (Inherited).</summary>
[ApiController,Authorize,Route("api/insights/tenants/{tenantId:guid}")]
public sealed class TenantEngagementPolicyController(ISender mediator):ControllerBase
{
    [HttpGet("engagement-signals")]
    public Task<IReadOnlyList<SignalDefinitionView>> Signals(Guid tenantId,CancellationToken ct)=>mediator.Send(new GetSignalDefinitions(),ct);
    [HttpGet("engagement-policy")]
    public Task<EngagementPolicyView> Policy(Guid tenantId,CancellationToken ct)=>mediator.Send(new GetEngagementPolicy(tenantId),ct);
    [HttpPut("engagement-policy")]
    public Task<EngagementPolicyView> Save(Guid tenantId,EngagementPolicyInput input,CancellationToken ct)=>mediator.Send(new SaveEngagementPolicy(tenantId,input),ct);
    [HttpDelete("engagement-policy")]
    public Task<EngagementPolicyView> Reset(Guid tenantId,[FromQuery]long expectedVersion,CancellationToken ct)=>mediator.Send(new ResetEngagementPolicy(tenantId,expectedVersion),ct);
}
