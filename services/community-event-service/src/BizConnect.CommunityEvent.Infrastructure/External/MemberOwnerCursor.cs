using System.Text.Json;

namespace BizConnect.CommunityEvent.Infrastructure.External;
/// <summary>Paging cursor of Company Membership's member-owner-accounts: pages go after the last company already read.</summary>
internal static class MemberOwnerCursor
{
    public static string Query(Guid? after) => after is { } id ? $"&after={id:D}" : "";

    public static Guid? Next(JsonElement page) =>
        page.TryGetProperty("nextAfter", out var next) && next.ValueKind == JsonValueKind.String ? next.GetGuid() : null;
}
