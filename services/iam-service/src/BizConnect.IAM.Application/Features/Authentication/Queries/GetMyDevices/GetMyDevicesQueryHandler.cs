using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;

public sealed class GetMyDevicesQueryHandler(AuthenticationService authentication) : IRequestHandler<GetMyDevicesQuery, IReadOnlyList<DeviceView>>
{
    public Task<IReadOnlyList<DeviceView>> Handle(GetMyDevicesQuery request, CancellationToken cancellationToken)
        => authentication.DevicesAsync(request.AccountId, cancellationToken, request.PageNumber, request.PageSize);
}
