using BizConnect.Contracts.Notification.V1;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Features.MobilePush.Commands.KeepSignedInDevices;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Accounts = BizConnect.Notification.Application.Features.MobilePush.SignedInAccount;

namespace BizConnect.Notification.API.GrpcServices;

public sealed class GrpcPushDeviceService(IMediator mediator) : NotificationPushDevices.NotificationPushDevicesBase
{
    private const int MaxAccounts = 200;

    [Authorize(Policy = InternalDeliveryAuthentication.Policy)]
    public override async Task<KeepSignedInResponse> KeepSignedIn(KeepSignedInRequest request, ServerCallContext context)
    {
        if (request.Accounts.Count is 0 or > MaxAccounts || request.ReadAtUnixMs is <= 0 or > 253_402_300_799_999) throw Invalid();
        var accounts = request.Accounts.Select(x => new Accounts(Id(x.AccountId), x.SessionIds.Select(Id).ToArray())).ToArray();
        var revoked = await mediator.Send(
            new KeepSignedInDevicesCommand(accounts, DateTimeOffset.FromUnixTimeMilliseconds(request.ReadAtUnixMs)), context.CancellationToken);
        return new KeepSignedInResponse { Revoked = revoked };
    }

    private static Guid Id(string value) => Guid.TryParse(value, out var id) && id != Guid.Empty ? id : throw Invalid();
    private static RpcException Invalid() => new(new Status(StatusCode.InvalidArgument, "INVALID_PUSH_DEVICE"));
}
