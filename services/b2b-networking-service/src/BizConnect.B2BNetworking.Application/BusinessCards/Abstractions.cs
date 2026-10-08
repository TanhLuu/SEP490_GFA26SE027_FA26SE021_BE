using System.Security.Cryptography;
using System.Text;
using BizConnect.B2BNetworking.Domain;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public static class BusinessCardTokens
{
    public static string Generate() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
    public static bool Valid(string? token)
    {
        if (token is null || token.Length != 43 || token.Any(c => !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_'))) return false;
        // Reject alternate encodings of the final partial base64 group.
        var bytes = Convert.FromBase64String(token.Replace('-', '+').Replace('_', '/') + "=");
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_') == token;
    }
}
public static class BusinessCardVisibility
{
    public static bool CanResolve(string status, string visibility, bool ownCompany, bool sharedEligibleMembership) =>
        DiscoveryVisibility.CanSee(status, visibility, ownCompany, sharedEligibleMembership);
}
public sealed record BusinessCardView(Guid BusinessCardId, Guid CompanyId, string DisplayName, string? PositionTitle,
    string Status, DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt)
{
    public static BusinessCardView From(BusinessCard x) => new(x.BusinessCardId, x.CompanyId, x.DisplayName, x.PositionTitle, x.Status, x.IssuedAt, x.ExpiresAt);
}
public sealed record IssuedBusinessCardView(BusinessCardView Card, string QrToken);
public sealed record BusinessCardQrView(Guid BusinessCardId, Guid CompanyId, string DisplayName, string? PositionTitle, string CompanyDisplayName);
public interface IBusinessCardRepository
{
    Task<CompanySearchProjection?> CompanyAsync(Guid company, CancellationToken ct);
    Task<BusinessCard?> OwnAsync(Guid company, Guid account, Guid id, CancellationToken ct);
    Task<BusinessCard?> ByHashAsync(byte[] hash, CancellationToken ct);
    Task<bool> SharedMembershipAsync(Guid tenant, Guid scannerCompany, Guid cardCompany, CancellationToken ct);
    void Add(BusinessCard card);
    Task<PagedResult<BusinessCardView>> OwnListAsync(Guid company, Guid account, int page, int size, CancellationToken ct);
}
public interface IBusinessCardUnitOfWork { Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct); }
public static class BusinessCardExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (BusinessCardRuleViolation e) { throw new RequestFailure(400, e.Message); }
    }
}
public sealed record BusinessCardChangedV1(Guid BusinessCardId, Guid CompanyId, string Status, DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt);

