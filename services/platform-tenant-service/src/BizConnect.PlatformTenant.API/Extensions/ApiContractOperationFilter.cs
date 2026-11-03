using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.PlatformTenant.API.Extensions;
public sealed class ApiContractOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var authorization = context.MethodInfo.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Concat(context.MethodInfo.DeclaringType!.GetCustomAttributes(true).OfType<AuthorizeAttribute>()).ToArray();
        operation.Extensions["x-authorization-policy"] = new OpenApiString(string.Join(",", authorization.Select(a => a.Policy).Distinct()));
        var schema = context.SchemaGenerator.GenerateSchema(typeof(ProblemDetails), context.SchemaRepository);
        foreach (var(code, description)in new[]
        {
            ("400", "Invalid input"),
            ("401", "Authentication required"),
            ("403", "Role or tenant scope denied"),
            ("404", "Resource not found or inaccessible"),
            ("409", "Lifecycle or concurrency conflict")
        }

        )
        {
            operation.Responses.TryAdd(code, new OpenApiResponse { Description = description, Content = new Dictionary<string, OpenApiMediaType> { ["application/problem+json"] = new() { Schema = schema } } });
        }
    }
}
