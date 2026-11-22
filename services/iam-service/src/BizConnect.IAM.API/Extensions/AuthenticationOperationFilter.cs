using BizConnect.IAM.Application.Features.Authentication;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.IAM.API.Extensions;

/// <summary>Login returns either a token pair or an MFA challenge; both use HTTP 200.</summary>
public sealed class AuthenticationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType?.Name != "AuthenticationController" || context.MethodInfo.Name != "Login") return;
        operation.Responses["200"] = new OpenApiResponse
        {
            Description = "Token pair, PASSWORD_CHANGE_REQUIRED, MFA_REQUIRED, or MFA_ENROLLMENT_REQUIRED. A challenge is not an access token.",
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/json"] = new()
                {
                    Schema = new OpenApiSchema
                    {
                        OneOf = new List<OpenApiSchema>
                        {
                            context.SchemaGenerator.GenerateSchema(typeof(TokenPair), context.SchemaRepository),
                            context.SchemaGenerator.GenerateSchema(typeof(MfaChallengeResult), context.SchemaRepository)
                        }
                    }
                }
            }
        };
    }
}
