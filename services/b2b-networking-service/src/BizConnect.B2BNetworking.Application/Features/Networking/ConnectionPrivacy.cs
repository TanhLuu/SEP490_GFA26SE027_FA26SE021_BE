using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Application.Features.Networking;

/// Blocking is private to the company that performed it. UNAVAILABLE is a read-only view,
/// not a persisted relationship status or an allowed domain transition.
public static class ConnectionPrivacy
{
    public const string Unavailable = "UNAVAILABLE";
    public static readonly IReadOnlySet<string> ReadStatuses =
        Enum.GetNames<ConnectionStatus>().Append(Unavailable).ToHashSet(StringComparer.Ordinal);

    public static string Status(string status, Guid? blockedByCompany, Guid viewer) =>
        status == "BLOCKED" && blockedByCompany != viewer ? Unavailable : status;

    public static ConnectionView ForViewer(ConnectionView value, Guid viewer)
    {
        if (viewer != value.CompanyAId && viewer != value.CompanyBId)
            throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
        var hidden = value.Status == "BLOCKED" && value.BlockedByCompanyId != viewer;
        return value with
        {
            Status = Status(value.Status, value.BlockedByCompanyId, viewer),
            BlockedByCompanyId = value.Status == "BLOCKED" && value.BlockedByCompanyId == viewer ? viewer : null,
            ClosedAt = hidden ? null : value.ClosedAt
        };
    }

    public static void RequireAvailableTo(Connection value, Guid viewer)
    {
        if (value.Status == ConnectionStatus.BLOCKED && value.BlockedByCompanyId != viewer)
            throw new RequestFailure(409, "CONNECTION_UNAVAILABLE");
    }
}
