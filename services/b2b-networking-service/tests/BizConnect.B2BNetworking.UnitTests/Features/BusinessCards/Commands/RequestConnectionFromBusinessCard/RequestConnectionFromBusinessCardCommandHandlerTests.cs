using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;

public sealed class RequestConnectionFromBusinessCardCommandHandlerTests
{
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    private static Task<BusinessCardDetails> Scan(string qr, bool package = true) =>
        new ResolveBusinessCardQrQueryHandler(new BusinessCardResolver(new CardProfiles(), new PackageAccess(package))).Handle(new ResolveBusinessCardQrQuery(qr), default);
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Scan(Guid scanned, bool package = true, string? qr = null) =>
        new Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard.RequestConnectionFromBusinessCardCommandHandler(
                new Application.Features.BusinessCards.BusinessCardResolver(new CardProfiles(), new PackageAccess(package)), _w.Requests(), _w.Actor)
            .Handle(new(_w.A, qr ?? Application.Features.BusinessCards.CompanyCardQr.For(scanned), _w.Tenant), default);

    [Fact]
    public async Task OnlyForOwnCompany() => Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() =>
        new RequestConnectionFromBusinessCardCommandHandler(null!, null!, TestActor.Owner(_b)).Handle(new RequestConnectionFromBusinessCardCommand(_a, CompanyCardQr.For(_b), Guid.NewGuid()), default))).Status);


}
