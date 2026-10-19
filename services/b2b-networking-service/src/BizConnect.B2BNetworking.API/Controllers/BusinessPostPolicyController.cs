using BizConnect.B2BNetworking.Application.BusinessNeeds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[ApiController, Authorize, Route("api/admin/business-post-policy")]
public sealed class BusinessPostPolicyAdminController(BusinessPostPolicyService service) : ControllerBase
{
    [HttpGet] public Task<PostDisplayPolicyView> Get(CancellationToken ct) => service.ReadAsync(true, ct);
    [HttpPut] public Task<PostDisplayPolicyView> Save(BusinessPostPolicyInput input, CancellationToken ct) => service.SaveAsync(input, ct);
}
[ApiController, Authorize, Route("api/b2b/post-display-policy")]
public sealed class BusinessPostPolicyController(BusinessPostPolicyService service) : ControllerBase
{
    [HttpGet] public Task<PostDisplayPolicyView> Get(CancellationToken ct) => service.ReadAsync(false, ct);
}
