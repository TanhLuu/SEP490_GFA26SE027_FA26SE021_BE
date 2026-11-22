using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;

public sealed class ResolveBusinessCardQrQueryHandler(BusinessCardResolver resolver) : IRequestHandler<ResolveBusinessCardQrQuery, BusinessCardDetails>
{
    public Task<BusinessCardDetails> Handle(ResolveBusinessCardQrQuery r, CancellationToken ct) => resolver.ResolveAsync(r.QrData, ct);
}
