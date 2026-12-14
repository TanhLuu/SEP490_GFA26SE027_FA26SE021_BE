using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.LookupTaxRegistry;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.LookupTaxRegistry;

public sealed class LookupTaxRegistryQueryHandlerTests
{
    private readonly TestActor _actor = new();
    private readonly FakeRegistry _registry = new();

    private Task<TaxRegistryLookup> Lookup(string taxId) =>
        new LookupTaxRegistryQueryHandler(_registry, _actor).Handle(new(taxId), default);

    [Fact]
    public async Task ReturnsTheAuthorityRecordForACanonicalTaxId()
    {
        _registry.Records["0101248141-001"] = new("0101248141-001", "Chi nhánh FPT", null, null, "Hà Nội", "NNT đang hoạt động", null);

        var result = await Lookup(" 0101248141001 ");

        Assert.Equal(("0101248141-001", true, "Chi nhánh FPT"), (result.TaxId, result.Found, result.Record?.Name));
    }

    [Fact]
    public async Task UnknownTaxIdIsReportedAsNotFound()
    {
        var result = await Lookup("0123456789"); // stored before the check digit was verified: still looked up

        Assert.Equal(("0123456789", false, null), (result.TaxId, result.Found, result.Record));
        Assert.Equal(["0123456789"], _registry.Calls);
    }

    [Fact]
    public async Task MalformedTaxIdNeverLeavesThePlatform()
    {
        await Expect.Failure(() => Lookup("01012481"), "COMPANY_TAX_ID_INVALID", 400);
        Assert.Empty(_registry.Calls);
    }

    [Fact]
    public async Task OnlyTheSuperAdminCanLookUp()
    {
        _actor.SuperAdmin = false;

        await Expect.Failure(() => Lookup("0101248141"), "SUPER_ADMIN_REQUIRED");
        Assert.Empty(_registry.Calls);
    }

    private sealed class FakeRegistry : ITaxRegistry
    {
        public Dictionary<string, TaxRegistryRecord> Records { get; } = [];
        public List<string> Calls { get; } = [];

        public Task<TaxRegistryRecord?> FindAsync(string taxId, CancellationToken ct)
        {
            Calls.Add(taxId);
            return Task.FromResult(Records.GetValueOrDefault(taxId));
        }
    }
}
