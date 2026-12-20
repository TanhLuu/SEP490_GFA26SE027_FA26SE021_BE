using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;

/// <summary>
/// Scanning a company business card resolves an active company in a B2B package and starts the normal
/// connection-request workflow; self-scans, malformed QR data, blocked partners and duplicate requests are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RequestConnectionFromBusinessCardCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private BusinessCardResolver Resolver(bool package = true, RequestFailure? companyFailure = null) =>
        new(new CardProfiles(), new PackageAccess(package) { CompanyFailure = companyFailure });

    private Task<ConnectionView> Scan(Guid scanned, string? qr = null, bool package = true,
        RequestFailure? companyFailure = null, Guid? actingCompany = null, string? reason = null) =>
        new RequestConnectionFromBusinessCardCommandHandler(Resolver(package, companyFailure), _w.Requests(), _w.Actor)
            .Handle(new(actingCompany ?? _w.A, qr ?? CompanyCardQr.For(scanned), _w.Tenant, reason), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ValidScanRequestsConnectionWithDirectContext()
    {
        var view = await Scan(_w.B, reason: "Met at the expo");

        var pair = CompanyPairRules.Create(_w.A, _w.B);
        Assert.Equal((pair.CompanyAId, pair.CompanyBId, "PENDING"), (view.CompanyAId, view.CompanyBId, view.Status));
        Assert.Equal(_w.A, view.RequestedByCompanyId);
        Assert.Single(_w.Networking.Connections);
        Assert.Single(_w.Networking.History);
        Assert.Equal(ConnectionSourceType.DIRECT, Assert.Single(_w.Networking.Contexts).SourceType);
        Assert.Contains("BizConnect.B2BNetworking.ConnectionRequested.v1", _w.Outbox.Types);
        Assert.Equal(1, _w.Benefits.Consumed);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InactiveScannedCompanyIsHiddenAsNotFound()
    {
        await Expect.Failure(() => Scan(_w.B, companyFailure: new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED")),
            "BUSINESS_CARD_QR_NOT_FOUND", 404);

        Assert.Empty(_w.Networking.Connections);
        Assert.Empty(_w.Networking.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ScanningOwnCardIsRejectedAsInvalidPair()
    {
        await Expect.Failure(() => Scan(_w.A), "INVALID_CONNECTION_PAIR", 400);

        Assert.Empty(_w.Networking.Connections);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DuplicatePendingRequestIsRejectedWithoutCharge()
    {
        _w.Connection(ConnectionStatus.PENDING);

        await Expect.Failure(() => Scan(_w.B), "CONNECTION_PAIR_ALREADY_PENDING", 409);

        Assert.Single(_w.Networking.Connections);
        Assert.Empty(_w.Networking.History);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }
}
