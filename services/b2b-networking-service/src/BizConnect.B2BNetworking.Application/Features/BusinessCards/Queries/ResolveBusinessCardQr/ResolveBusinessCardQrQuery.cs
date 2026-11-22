using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;

public sealed record ResolveBusinessCardQrQuery(string QrData) : IQuery<BusinessCardDetails>;
