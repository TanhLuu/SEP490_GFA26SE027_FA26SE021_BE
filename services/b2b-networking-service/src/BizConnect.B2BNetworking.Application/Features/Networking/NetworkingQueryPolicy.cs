using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking;

public static class NetworkingQueryPolicy
{
    public static void Validate(ICurrentActor actor, Guid company, int page, int size, string? status = null, bool introductions = false)
    {
        NetworkingExecution.Owner(actor, company);
        _ = new Pagination(page, size).Offset;
        if (status is not null && !(introductions ? Enum.GetNames<IntroductionStatus>().ToHashSet(StringComparer.Ordinal) : ConnectionPrivacy.ReadStatuses).Contains(status))
            throw new RequestFailure(400, "INVALID_NETWORKING_FILTER");
    }
}
