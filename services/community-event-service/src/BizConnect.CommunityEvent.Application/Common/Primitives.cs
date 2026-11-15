namespace BizConnect.CommunityEvent.Application.Common;
public sealed class UnauthenticatedException : Exception;
public sealed class ForbiddenException(string? code = null) : Exception
{
    public string? Code { get; } = code;
}
public sealed class NotFoundException : Exception;
public sealed class ConflictException : Exception;
public sealed class ExternalDependencyUnavailableException : Exception;
public sealed record PageRequest
{
    public int Page { get; }
    public int PageSize { get; }
    public int Offset => checked((Page - 1) * PageSize);

    public PageRequest(int page = 1, int pageSize = 20)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            throw new ArgumentException("Page must be positive and page size between 1 and 100.");
        Page = page;
        PageSize = pageSize;
    }
}

public sealed record PageResult<T>(IReadOnlyList<T> Items, long TotalCount, int Page, int PageSize);
// Future business entities implement this; integration messages deliberately do not.
public interface IVersionedEntity
{
    long Version { get; }
}
