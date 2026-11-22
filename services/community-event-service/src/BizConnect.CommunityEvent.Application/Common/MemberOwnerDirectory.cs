namespace BizConnect.CommunityEvent.Application.Common;
/// <summary>How many member owner accounts the association has now (the audience of member notices).</summary>
public interface IMemberOwnerDirectory
{
    /// <summary>Null when the membership service cannot answer; callers degrade instead of failing.</summary>
    Task<int?> CountAsync(Guid tenant, CancellationToken ct);
}
