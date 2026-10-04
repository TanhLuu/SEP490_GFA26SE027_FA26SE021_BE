using BizConnect.CompanyMembership.Application;
using BizConnect.CompanyMembership.Infrastructure;
using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Business;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
// APIs accept document metadata, never binary uploads. Bound JSON intake before model binding.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1024 * 1024);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" });
    options.OperationFilter<BearerOperationFilter>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BusinessErrors>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IBusinessActor, BusinessActor>();
builder.Services.AddAuthentication("IAM").AddScheme<AuthenticationSchemeOptions, IamAuthentication>("IAM", _ => { });
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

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
// Preserve /health liveness; readiness separately checks DB and the opt-in broker consumer.
app.MapHealthChecks("/health", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.Run();

public partial class Program { }

