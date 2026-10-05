using Microsoft.OpenApi.Models;

namespace BizConnect.PlatformTenant.API.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddPlatformTenantSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SupportNonNullableReferenceTypes();
            options.OperationFilter<ApiContractOperationFilter>();
            options.SchemaFilter<DtoNullabilitySchemaFilter>();
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "BizConnect Platform & Tenant API",
                Version = "v1"
            });

            var bearerScheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Description = "Enter the IAM access token. Swagger adds the Bearer prefix.",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            };

            options.AddSecurityDefinition("Bearer", bearerScheme);
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [bearerScheme] = Array.Empty<string>()
            });
        });

        return services;
    }
}
