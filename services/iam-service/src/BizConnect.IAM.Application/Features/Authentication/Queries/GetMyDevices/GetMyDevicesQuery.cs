using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;

public sealed record GetMyDevicesQuery(Guid AccountId, int PageNumber, int PageSize) : IQuery<IReadOnlyList<DeviceView>>;
