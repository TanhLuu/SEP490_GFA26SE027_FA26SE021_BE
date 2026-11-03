using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;

public sealed record RequestConnectionFromBusinessCardCommand(Guid CompanyId, string QrData, Guid TenantId, string? Reason = null) : ICommand<ConnectionView>;
