using System.Net;
using System.Text;
using BizConnect.PlatformTenant.API.Integration;
using BizConnect.PlatformTenant.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;
public sealed class CompanySupportRelationsTests
{
    [Fact]
    public async Task Current_relationships_and_departed_memberships_are_unioned_for_the_verified_caller()
    {
        var current=Guid.NewGuid();var departed=Guid.NewGuid();var company=Guid.NewGuid();var paths=new List<string>();
        using var http=new HttpClient(new Handler(request=>{
            Assert.Equal("Bearer",request.Headers.Authorization!.Scheme);Assert.Equal("synthetic",request.Headers.Authorization.Parameter);
            paths.Add(request.RequestUri!.AbsolutePath);
            return request.RequestUri.AbsolutePath.EndsWith("membership-applications") ? $"{{\"items\":[{{\"tenantId\":\"{current}\"}}]}}" : $"{{\"items\":[{{\"tenantId\":\"{departed}\"}}]}}";
        }));
        var ids=await Client(http).TenantIdsAsync(company,default);
        Assert.Equal(2,ids.Count);Assert.Contains(current,ids);Assert.Contains(departed,ids);
        Assert.All(paths,path=>Assert.StartsWith($"/api/companies/{company:D}/",path));
    }
    [Theory]
    [InlineData("http://unsafe.test/")]
    [InlineData("https://safe.test/unexpected")]
    [InlineData("https://safe.test/?q=value")]
    public async Task Invalid_configured_destinations_are_rejected_before_forwarding_credentials(string address)
    {
        using var http=new HttpClient(new Handler(_=>throw new Exception("Must not send")));
        await Assert.ThrowsAsync<ServiceUnavailableException>(()=>Client(http,address).TenantIdsAsync(Guid.NewGuid(),default));
    }
    [Fact]
    public async Task Malformed_relation_evidence_is_not_treated_as_an_empty_or_valid_list()
    {
        using var http=new HttpClient(new Handler(_=>"{}"));
        await Assert.ThrowsAsync<ServiceUnavailableException>(()=>Client(http).TenantIdsAsync(Guid.NewGuid(),default));
    }
    private static CompanySupportRelations Client(HttpClient http,string address="https://company.test/")
    {
        var context=new DefaultHttpContext();context.Request.Headers.Authorization="Bearer synthetic";
        return new(http,new HttpContextAccessor{HttpContext=context},new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"PlatformIntegration:CompanyBaseUrl",address}}).Build());
    }
    private sealed class Handler(Func<HttpRequestMessage,string> respond):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(respond(request),Encoding.UTF8,"application/json")});
    }
}
