using System.Net;
using System.Security.Cryptography;
using System.Text;
using BizConnect.InsightsAudit.Infrastructure.External;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;
using Microsoft.Extensions.Configuration;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

/// <summary>The owners' real JSON, field for field: the owner client refuses a field it does not know.</summary>
// SigningKey keeps one key for the process: the classes that sign with their own key must not run at the same time.
[Collection("signing-key")]
public sealed class OwnerMemberOpportunitiesTests : IDisposable
{
    private static readonly Guid Company = Guid.NewGuid(), Membership = Guid.NewGuid(), Package = Guid.NewGuid(), OldPackage = Guid.NewGuid(), Subject = Guid.NewGuid();
    private readonly string key = Path.GetTempFileName();
    private readonly List<Uri> asked = [];
    public OwnerMemberOpportunitiesTests() { using var rsa = RSA.Create(2048); File.WriteAllText(key, rsa.ExportPkcs8PrivateKeyPem()); }
    public void Dispose() => File.Delete(key);

    private static readonly string At = TestData.T0.ToString("O");
    private static string Head(Guid? company = null) => $"\"tenantId\":\"{TestData.Tenant}\",\"companyId\":\"{company ?? Company}\",\"capturedAt\":\"{At}\"";
    private static string MembershipJson() => $"{{{Head()},\"windowStart\":\"{At}\",\"windowEnd\":\"{At}\",\"signals\":{{\"MEMBERSHIP\":1}},\"membershipId\":\"{Membership}\",\"availability\":{{\"EVENTS_ATTENDED\":true}},"
        + $"\"renewal\":{{\"status\":\"ACTIVE\",\"endsAt\":\"{At}\",\"renewed\":false}},\"membershipPeriods\":[{{\"start\":\"{TestData.T0.AddDays(-30):O}\",\"end\":\"{TestData.T0.AddDays(-10):O}\",\"packageId\":\"{OldPackage}\"}},"
        + $"{{\"start\":\"{TestData.T0.AddDays(-10):O}\",\"end\":\"{At}\",\"packageId\":\"{Package}\"}}]}}";
    private static string CommunityJson(Guid? company = null) => $"{{{Head(company)},\"events\":[{{\"id\":\"{Subject}\",\"title\":\"Hội thảo\",\"startsAt\":\"{At}\",\"closesAt\":null}}],\"surveys\":[],\"votes\":[]}}";
    private static string TradeJson() => $"{{{Head()},\"ownActiveNeeds\":0,\"peerNeeds\":[{{\"id\":\"{Subject}\",\"title\":\"Cần mua gạo\",\"needType\":\"BUY\",\"companyName\":null,\"industry\":\"Thực phẩm\",\"publishedAt\":\"{At}\"}}]}}";

    private sealed class Owners(Func<Uri, string?> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(answer(request.RequestUri!) is { } json
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }

    private OwnerMemberOpportunities Reader(Func<string, string?> answer)
    {
        var settings = new Dictionary<string, string?> { ["OwnerSync:Issuer"] = "test", ["OwnerSync:KeyId"] = "test", ["OwnerSync:PrivateKeyPath"] = key };
        foreach (var owner in new[] { "company-membership-service", "community-event-service", "b2b-networking-service" })
        {
            settings[$"OwnerSync:{owner}:BaseUrl"] = $"https://{owner}.test/";
            settings[$"OwnerSync:{owner}:AllowedAuthority"] = $"{owner}.test";
        }
        var http = new HttpClient(new Owners(uri => { lock (asked) asked.Add(uri); return answer(uri.Host.Split('.')[0]); }));
        var clock = new FixedClock(TestData.T0);
        return new(new OwnerProjectionSync(http, new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), null!, null!, clock), clock);
    }

    private static string? All(string owner) => owner switch { "company-membership-service" => MembershipJson(), "community-event-service" => CommunityJson(), _ => TradeJson() };

    [Fact]
    public async Task TheOwnersAnswersAreReadForTheMembersCurrentPackage()
    {
        var open = await Reader(All).ReadAsync(TestData.Tenant, Company, default);

        Assert.Equal((TestData.T0, false), (open.Term!.EndsAt, open.Term.Renewed));
        Assert.Equal((Subject, "Hội thảo"), (open.Community!.Events.Single().Id, open.Community.Events.Single().Title));
        Assert.Equal((0, "Cần mua gạo"), (open.Trade!.OwnActiveNeeds, open.Trade.PeerNeeds.Single().Title));
        var query = asked.Single(u => u.Host.StartsWith("community")).Query;
        Assert.Contains($"membershipId={Membership:D}", query);
        Assert.Contains($"packageIds={Package:D}", query);
        Assert.DoesNotContain($"{OldPackage:D}", query);
    }

    [Fact]
    public async Task AnOwnerThatFailsOrAnswersForAnotherCompanyIsMissingOnItsOwn()
    {
        var noTrade = await Reader(o => o == "b2b-networking-service" ? null : All(o)).ReadAsync(TestData.Tenant, Company, default);
        Assert.True(noTrade is { Trade: null, Community: not null, Term: not null });

        var wrongCompany = await Reader(o => o == "community-event-service" ? CommunityJson(Guid.NewGuid()) : All(o)).ReadAsync(TestData.Tenant, Company, default);
        Assert.True(wrongCompany is { Community: null, Trade: not null, Term: not null });

        // Without the membership it is unknown which surveys and votes are open to the member.
        var noMembership = await Reader(o => o == "company-membership-service" ? null : All(o)).ReadAsync(TestData.Tenant, Company, default);
        Assert.True(noMembership is { Term: null, Community: null, Trade: not null });
    }
}
