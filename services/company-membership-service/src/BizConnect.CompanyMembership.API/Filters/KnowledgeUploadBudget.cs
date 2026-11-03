using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.GetUploadBudget;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;

using BizConnect.CompanyMembership.Application.Common;
using MediatR;
namespace BizConnect.CompanyMembership.API.Filters;
public sealed class KnowledgeUploadBudget(MediatR.IMediator mediator) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        Rules.Require(request.Query["tenantId"].Count == 1 && Guid.TryParse(request.Query["tenantId"], out _), 400, "INVALID_TENANT_ID");
        var budget = await mediator.Send(new GetKnowledgeUploadBudgetQuery(Guid.Parse(request.Query["tenantId"]!), request.ContentLength), context.HttpContext.RequestAborted);
        var maximum = budget.MaximumRequestBytes;
        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = maximum;
        context.HttpContext.Features.Set<IFormFeature>(new FormFeature(request, new FormOptions { MultipartBodyLengthLimit = budget.MaximumFileBytes }));
        await next();
    }
}
