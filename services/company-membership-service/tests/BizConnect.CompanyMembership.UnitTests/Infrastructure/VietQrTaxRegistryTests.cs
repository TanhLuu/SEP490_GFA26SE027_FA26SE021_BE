using System.Net;
using System.Text;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Infrastructure.External;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Infrastructure;

public sealed class VietQrTaxRegistryTests
{
    private const string Fpt = """
        {"code":"00","desc":"Success - Thành công","data":{"id":"0101248141","name":"CÔNG TY CỔ PHẦN FPT","internationalName":"FPT CORPORATION","shortName":"FPT CORP","address":"Số 10 phố Phạm Văn Bạch, Phường Cầu Giấy, TP Hà Nội","status":"NNT đang hoạt động"},"metadata":{"updatedAt":"2026-11-26T11:19:35.000Z"}}
        """;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    [Fact]
    public async Task ReadsTheTaxpayerAndCachesIt()
    {
        var handler = new Stub(HttpStatusCode.OK, Fpt);
        var registry = Registry(handler);

        var first = await registry.FindAsync("0101248141", default);
        var second = await registry.FindAsync("0101248141", default);

        Assert.Equal(("CÔNG TY CỔ PHẦN FPT", "FPT CORP", "NNT đang hoạt động"), (first?.Name, first?.ShortName, first?.Status));
        Assert.Equal(new DateTimeOffset(2026, 11, 26, 11, 19, 35, TimeSpan.Zero), first?.UpdatedAt);
        Assert.Equal(first, second);
        Assert.Equal(["https://tax.example.test/v2/business/0101248141"], handler.Requests);
    }

    [Fact]
    public async Task UnknownTaxIdIsNotFound()
    {
        var registry = Registry(new Stub(HttpStatusCode.OK, """{"code":"51","desc":"Tax not found","data":null}"""));

        Assert.Null(await registry.FindAsync("0101248142", default));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, Fpt)]
    [InlineData(HttpStatusCode.OK, "<html>maintenance</html>")]
    [InlineData(HttpStatusCode.OK, """{"code":"99","desc":"Internal error","data":null}""")]
    [InlineData(HttpStatusCode.OK, """{"code":"00","data":{"id":"0300588569","name":"Another taxpayer"}}""")]
    public async Task AnUnusableAnswerIsReportedAsUnavailableAndNotCached(HttpStatusCode status, string body)
    {
        var handler = new Stub(status, body);
        var registry = Registry(handler);

        var failure = await Assert.ThrowsAsync<BusinessException>(() => registry.FindAsync("0101248141", default));
        await Assert.ThrowsAsync<BusinessException>(() => registry.FindAsync("0101248141", default));

        Assert.Equal((503, "TAX_REGISTRY_UNAVAILABLE"), (failure.Status, failure.Code));
        Assert.Equal(2, handler.Requests.Count);
    }

    private VietQrTaxRegistry Registry(HttpMessageHandler handler) => new(new HttpClient(handler), _cache,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["TaxRegistry:BaseUrl"] = "https://tax.example.test/" }).Build());

    private sealed class Stub(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
