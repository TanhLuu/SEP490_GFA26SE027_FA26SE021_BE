using BizConnect.Caching;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Application;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi.Models;

var builder=WebApplication.CreateBuilder(args);
builder.Services.AddBizConnectRedis();
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues:false));
    options.JsonSerializerOptions.UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.OperationFilter<BillingSwaggerPolicy>();
    options.AddSecurityDefinition("Bearer",new OpenApiSecurityScheme { Type=SecuritySchemeType.Http,Scheme="bearer" });
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BillingErrors>();
builder.Services.AddHealthChecks();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuthentication("Billing").AddScheme<AuthenticationSchemeOptions,BillingAuthentication>("Billing",_=>{})
    .AddScheme<AuthenticationSchemeOptions,BillingServiceAuthentication>(BillingServiceAuthentication.SchemeName,_=>{});
builder.Services.AddAuthorization();

builder.Services.AddGrpc(options => options.Interceptors.Add<BizConnect.BillingPayment.API.GrpcServices.GrpcFaultInterceptor>());
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,BizConnect.BillingPayment.API.Security.InsightsReadAuthentication>("InsightsRead",_=>{});
var app=builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if(app.Environment.IsDevelopment()){app.UseSwagger();app.UseSwaggerUI();}
if(app.Configuration.GetValue<bool>("HttpsRedirection:Enabled"))app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseBizConnectRedis();
app.MapGrpcService<BizConnect.BillingPayment.API.GrpcServices.GrpcMembershipFeeService>();
app.MapGrpcService<BizConnect.BillingPayment.API.GrpcServices.GrpcSubscriptionInvoiceService>();
app.MapGrpcService<BizConnect.BillingPayment.API.GrpcServices.GrpcInsightsSyncService>();
app.MapControllers();
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = entry => entry.Tags.Contains("readiness") });
app.Run();
public partial class Program { }
