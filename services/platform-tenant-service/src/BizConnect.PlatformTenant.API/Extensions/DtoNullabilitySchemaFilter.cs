using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Reflection;
using System.Text.Json;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.PlatformTenant.API.Extensions;
public sealed class DtoNullabilitySchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        var nullability = new NullabilityInfoContext();
        foreach (var property in context.Type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var name = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            if (!schema.Properties.TryGetValue(name, out var field))
                continue;
            var nullable = Nullable.GetUnderlyingType(property.PropertyType)is not null || nullability.Create(property).ReadState == NullabilityState.Nullable;
            if (nullable && field.Reference is not null)
                schema.Properties[name] = new OpenApiSchema
                {
                    Nullable = true,
                    AllOf = [new OpenApiSchema
                    {
                        Reference = field.Reference
                    }

                    ]
                };
            else
                field.Nullable = nullable;
        }
    }
}
