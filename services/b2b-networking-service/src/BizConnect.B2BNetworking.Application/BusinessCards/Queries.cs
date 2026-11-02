using MediatR;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public sealed record ResolveBusinessCardQrQuery(string QrData) : IRequest<BusinessCardDetails>;
public sealed class BusinessCardResolver(IBusinessCardProfiles profiles, IB2BPackageAccess package)
{
    public async Task<BusinessCardDetails> ResolveAsync(string data, CancellationToken ct)
    {
        var company = CompanyCardQr.Read(data) ?? throw new RequestFailure(404, "BUSINESS_CARD_QR_NOT_FOUND");
        // The package boundary refreshes the target company once before checking its memberships.
        try { await package.RequireCompanyAsync(company, ct); }
        catch (RequestFailure error) when (error.Code == "ACTIVE_COMPANY_REQUIRED")
        { throw new RequestFailure(404, "BUSINESS_CARD_QR_NOT_FOUND"); }
        // The authoritative public profile applies the owner's contact-visibility settings.
        return await profiles.ReadAsync(company, false, ct);
    }
}
public sealed class ResolveBusinessCardQrHandler(BusinessCardResolver resolver) : IRequestHandler<ResolveBusinessCardQrQuery, BusinessCardDetails>
{
    public Task<BusinessCardDetails> Handle(ResolveBusinessCardQrQuery r, CancellationToken ct) => resolver.ResolveAsync(r.QrData, ct);
}
