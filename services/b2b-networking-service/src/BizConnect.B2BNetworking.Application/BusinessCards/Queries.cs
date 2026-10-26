using MediatR;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public sealed record ResolveBusinessCardQrQuery(string QrData) : IRequest<BusinessCardDetails>;
public sealed class BusinessCardResolver(IBusinessCardProfiles profiles, ICompanyAuthority source, IB2BPackageAccess package)
{
    public async Task<BusinessCardDetails> ResolveAsync(string data, CancellationToken ct)
    {
        var company = CompanyCardQr.Read(data) ?? throw new RequestFailure(404, "BUSINESS_CARD_QR_NOT_FOUND");
        if (!await source.RefreshAsync(company, ct)) throw new RequestFailure(404, "BUSINESS_CARD_QR_NOT_FOUND");
        await package.RequireCompanyAsync(company, ct);
        // The authoritative public profile applies the owner's contact-visibility settings.
        return await profiles.ReadAsync(company, false, ct);
    }
}
public sealed class ResolveBusinessCardQrHandler(BusinessCardResolver resolver) : IRequestHandler<ResolveBusinessCardQrQuery, BusinessCardDetails>
{
    public Task<BusinessCardDetails> Handle(ResolveBusinessCardQrQuery r, CancellationToken ct) => resolver.ResolveAsync(r.QrData, ct);
}
