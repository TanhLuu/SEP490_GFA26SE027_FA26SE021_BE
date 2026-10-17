using MediatR;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public sealed record GetMyBusinessCardsQuery(Guid CompanyId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<BusinessCardView>>;
public sealed record ResolveBusinessCardQrQuery(string QrToken) : IRequest<BusinessCardQrView>;
public sealed class GetMyBusinessCardsHandler(IBusinessCardRepository repository, ICurrentActor actor) : IRequestHandler<GetMyBusinessCardsQuery, PagedResult<BusinessCardView>>
{
    public Task<PagedResult<BusinessCardView>> Handle(GetMyBusinessCardsQuery r, CancellationToken ct)
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId); _ = new Pagination(r.Page, r.PageSize).Offset;
        return repository.OwnListAsync(r.CompanyId, account, r.Page, r.PageSize, ct);
    }
}
public sealed class BusinessCardResolver(IBusinessCardRepository repository, IClock clock, ICompanyAuthority source, IB2BPackageAccess package, IBusinessCardShareTokens? shareTokens = null)
{
    private static RequestFailure NotFound() => new(404, "BUSINESS_CARD_QR_NOT_FOUND");
    public async Task<BusinessCardQrView> ResolveAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 2048) throw NotFound();
        BusinessCard? card;
        if (token.StartsWith("bc1.", StringComparison.Ordinal))
        {
            var share = shareTokens?.Read(token);
            if (share is null) throw NotFound();
            card = await repository.ByIdAsync(share.CardId, ct);
            if (card is null || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(card.QrTokenHash, share.Fingerprint)) throw NotFound();
        }
        else
        {
            if (!BusinessCardTokens.Valid(token)) throw NotFound();
            card = await repository.ByHashAsync(BusinessCardTokens.Hash(token), ct);
        }
        if (card is null || !card.IsUsable(clock.UtcNow)) throw NotFound();
        if (!await source.RefreshAsync(card.CompanyId, ct)) throw NotFound();
        await package.RequireCompanyAsync(card.CompanyId, ct);
        var company = await repository.CompanyAsync(card.CompanyId, ct);
        if (company is null) throw NotFound();
        if (company.Status != "ACTIVE") throw NotFound();
        // No raw projection, contacts, storage key, owner account, hash or token returned.
        return new(card.BusinessCardId, card.CompanyId, card.DisplayName, card.PositionTitle, company.DisplayName);
    }
}
public sealed class ResolveBusinessCardQrHandler(BusinessCardResolver resolver) : IRequestHandler<ResolveBusinessCardQrQuery, BusinessCardQrView>
{
    public Task<BusinessCardQrView> Handle(ResolveBusinessCardQrQuery r, CancellationToken ct) => resolver.ResolveAsync(r.QrToken, ct);
}

