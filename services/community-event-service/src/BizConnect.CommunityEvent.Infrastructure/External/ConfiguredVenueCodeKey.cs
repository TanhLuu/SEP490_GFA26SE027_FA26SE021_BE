using BizConnect.CommunityEvent.Application.Features.CheckIn;

namespace BizConnect.CommunityEvent.Infrastructure.External;
/// <summary>`CheckIn:VenueCodeKey`: base64, at least 32 bytes. Absent or invalid keeps venue check-in unavailable.</summary>
public sealed class ConfiguredVenueCodeKey(IConfiguration configuration) : IVenueCodeKey
{
    private readonly byte[]? _key = Read(configuration["CheckIn:VenueCodeKey"]);
    public byte[]? Key => _key;

    private static byte[]? Read(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        try
        {
            var key = Convert.FromBase64String(value);
            return key.Length >= 32 ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
