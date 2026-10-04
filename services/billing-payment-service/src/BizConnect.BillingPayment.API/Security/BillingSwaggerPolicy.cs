using BizConnect.BillingPayment.API.Controllers;
using BizConnect.BillingPayment.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.BillingPayment.API.Security;

public sealed class BillingSwaggerPolicy : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType != typeof(MoMoIpnController))
        {
            if (context.MethodInfo.IsDefined(typeof(AuthorizeAttribute), true) ||
                context.MethodInfo.DeclaringType?.IsDefined(typeof(AuthorizeAttribute), true) == true)
                operation.Security = [new OpenApiSecurityRequirement
                { [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = Array.Empty<string>() }];
            var authorization = context.MethodInfo.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()
                .Concat(context.MethodInfo.DeclaringType?.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>() ?? []);
            if (authorization.Any(a => string.IsNullOrEmpty(a.AuthenticationSchemes)))
            {
                operation.Parameters ??= [];
                operation.Parameters.Add(new OpenApiParameter { Name="iamScopeType", In=ParameterLocation.Query,
                    Description="Context selector only; IAM verifies the effective role. Default PLATFORM.",
                    Schema=new OpenApiSchema { Type="string", Enum=new[]{"PLATFORM","TENANT","COMPANY","UNIT"}.Select(x => (Microsoft.OpenApi.Any.IOpenApiAny)new Microsoft.OpenApi.Any.OpenApiString(x)).ToList() } });
                operation.Parameters.Add(new OpenApiParameter { Name="iamScopeId", In=ParameterLocation.Query,
                    Description="Required nonempty UUID for TENANT/COMPANY/UNIT; omitted for PLATFORM. Not authorization evidence.",
                    Schema=new OpenApiSchema { Type="string", Format="uuid" } });
            }
            return;
        }
        // No document-wide Bearer requirement: public IPN authenticates only its signed body.
        foreach (var content in operation.RequestBody.Content.Values)
            content.Schema = context.SchemaGenerator.GenerateSchema(typeof(MoMoIpn), context.SchemaRepository);
        operation.Responses["204"] = new OpenApiResponse { Description = "Verified result accepted; no financial duplicates" };
    }
}
