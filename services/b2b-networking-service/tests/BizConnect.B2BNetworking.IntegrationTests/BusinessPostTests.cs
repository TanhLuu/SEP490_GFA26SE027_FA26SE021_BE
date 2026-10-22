using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;
public sealed class BusinessPostTests
{
    [Theory]
    [InlineData("BUY")]
    [InlineData("SELL")]
    public async Task OnlyTheBusinessOwnerMayPublishAndChangeItsPost(string direction)
    {
        var benefits = new RecordingMemberBenefits();
        await using var f = new FoundationFactory(memberBenefits: benefits); await f.InitializeAsync();
        var tenant = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid();
        foreach (var id in new[] { a, b }) { await f.SendAsync(FoundationFactory.Company(id)); await f.SendAsync(FoundationFactory.Membership(tenant, id)); }
        using var owner = Client(a); using var other = Client(b); using var admin = Client(a, "ASSOCIATION_ADMIN");
        var root = $"/api/companies/{a}/b2b/needs";
        var input = new BusinessNeedInput("Public post", "Business offer", direction, AssociationScopeTenantIds: [tenant]);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(root, input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(root, input)).StatusCode);
        var created = await owner.PostAsJsonAsync(root, input); Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var post = (await created.Content.ReadFromJsonAsync<BusinessNeedView>())!;
        Assert.Equal(a, post.CompanyId); Assert.Equal(direction, post.NeedType); Assert.Equal("DRAFT", post.Status);
        var publish = root + $"/{post.BusinessNeedId}/activate";
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(publish, new BusinessNeedVersionInput(post.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(publish, new BusinessNeedVersionInput(post.Version))).StatusCode);
        var reservation = Assert.Single(benefits.Consumed);
        Assert.Equal(tenant, reservation.TenantId); Assert.Equal(a, reservation.CompanyId);
        Assert.Equal("B2B_ACTIVE_BUSINESS_NEED", reservation.BenefitCode); Assert.Equal(1, reservation.Quantity);
        Assert.Empty(benefits.Released);
        var visible = await other.GetFromJsonAsync<PagedResult<BusinessNeedView>>($"/api/tenants/{tenant}/b2b/needs");
        Assert.Contains(visible!.Items, x => x.BusinessNeedId == post.BusinessNeedId);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"/api/tenants/{tenant}/b2b/opportunities", new {})).StatusCode);
        HttpClient Client(Guid company, string role = "BUSINESS_OWNER") {
            var c=f.CreateClient(); c.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role:role, tenantId:tenant)); return c;
        }
    }
}
