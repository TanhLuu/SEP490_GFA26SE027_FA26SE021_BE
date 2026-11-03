
namespace BizConnect.B2BNetworking.Domain.Rules;

public static class SourceVersionPolicy
{
    public static bool ShouldApply(long incoming, long stored) => incoming > stored;
}
