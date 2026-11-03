using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.B2BNetworking.API;

public sealed class BusinessNeedSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is not ("BusinessNeedInput" or "UpdateBusinessNeedInput" or "BusinessNeedView" or "BusinessNeedVersionInput" or "BusinessNeedExpiryInput")) return;
        if (context.Type.Name is "BusinessNeedInput" or "UpdateBusinessNeedInput")
        {
            schema.AdditionalPropertiesAllowed = false;
            schema.Required.Add("associationScopeTenantIds");
        }
        if (schema.Properties.TryGetValue("expiresAt", out var expiry))
            expiry.Description = "Display end in ISO 8601, strictly in the future. Creation: null selects the SA default from publication. Update: omitted preserves the deadline; null explicitly resets to the current default. Independent of delivery dates. At the deadline the post is CLOSED and must be reposted as a new draft.";
        SetEnum(schema, "needType", Enum.GetNames<NeedType>());
        SetEnum(schema, "status", Enum.GetNames<BusinessNeedStatus>());
        if (schema.Properties.TryGetValue("expectedVersion", out var expected))
        {
            expected.Minimum = 0;
            expected.Description = "Required optimistic concurrency version returned by the latest read; stale version returns 409.";
        }
        if (schema.Properties.TryGetValue("version", out var version))
            version.Description = "Optimistic concurrency token; starts at 0 and increments on every successful mutation.";
        if (schema.Properties.TryGetValue("associationScopeTenantIds", out var scopes))
        {
            scopes.MinItems = context.Type.Name == "BusinessNeedView" ? 0 : 1;
            scopes.MaxItems = 100;
            scopes.Description = "Explicit association scopes, each requiring ACTIVE owner membership. Duplicate IDs normalize; no global visibility is implied.";
        }
    }
    private static void SetEnum(OpenApiSchema schema, string property, IEnumerable<string> values)
    {
        if (schema.Properties.TryGetValue(property, out var field))
            field.Enum = values.Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
    }
}

public sealed class PaginationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        foreach (var parameter in operation.Parameters)
        {
            if (parameter.Name == "page") { parameter.Schema.Minimum = 1; parameter.Description = "One-based page (default 1)."; }
            if (parameter.Name == "pageSize")
            {
                parameter.Schema.Minimum = 1; parameter.Schema.Maximum = 100;
                parameter.Description = "Page size from 1 to 100 (default 20).";
            }
            if (parameter.Name == "needType")
                parameter.Schema.Enum = Enum.GetNames<NeedType>().Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
            if (parameter.Name == "status" && context.MethodInfo.DeclaringType?.Name == "BusinessNeedsController")
                parameter.Schema.Enum = Enum.GetNames<BusinessNeedStatus>().Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
        }
    }
}
