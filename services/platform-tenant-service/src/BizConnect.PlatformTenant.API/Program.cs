using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.API.ErrorHandling;
using BizConnect.PlatformTenant.Application;
using BizConnect.PlatformTenant.API.Extensions;
using BizConnect.PlatformTenant.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPlatformTenantAuthentication(builder.Configuration);
builder.Services.AddPlatformTenantSwagger();
builder.Services.AddPlatformTenantHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Enable only when an HTTPS endpoint or trusted TLS proxy is configured.
if (app.Configuration.GetValue<bool>("HttpsRedirection:Enabled"))
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapPlatformTenantHealthChecks();
app.Run();

public partial class Program { }

