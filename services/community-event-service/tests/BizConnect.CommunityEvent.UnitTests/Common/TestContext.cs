using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using MediatR;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class TestActor : ICurrentActor
{
    public bool IsAuthenticated { get; set; } = true;
    public Guid? AccountId { get; set; } = TestData.Account;
    public string? Role { get; set; } = "ASSOCIATION_ADMIN";
    public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
    public Guid? TenantId { get; set; } = TestData.Tenant;
    public Guid? CompanyId { get; set; } = TestData.Company;
    public string? Scope { get; set; } = "TENANT";
}
internal sealed class TestAccess : ICommunityAccessAuthorizer
{
    public Exception? Failure { get; set; }
    public List<(Guid Tenant, string Permission)> Calls { get; } = [];
    public void EnsureTenantPermission(Guid tenantId, string permissionCode)
    {
        Calls.Add((tenantId, permissionCode));
        if (Failure is not null) throw Failure;
    }
}
internal sealed class TestUnit : ICommunityUnitOfWork, IOutboxStore
{
    public int Saves { get; private set; }
    public Action? OnSave { get; set; }
    public List<OutboxMessage> Messages { get; } = [];
    public void Append(OutboxMessage message) => Messages.Add(message);
    public Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested(); OnSave?.Invoke(); Saves++; return Task.FromResult(1);
    }
}
// Some production handlers still require ISender. This collaborator records requests and
// supplies explicit downstream outcomes; it never dispatches handlers or starts MediatR.
internal sealed class TestRequests : ISender
{
    public Dictionary<Type, object?> Results { get; } = [];
    public List<object> Calls { get; } = [];
    public Exception? Failure { get; set; }
    public void Returns<T>(T value) => Results[typeof(T)] = value;
    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        Calls.Add(request); ct.ThrowIfCancellationRequested();
        if (Failure is not null) throw Failure;
        if (!Results.TryGetValue(typeof(TResponse), out var result)) throw new InvalidOperationException("Arrange an explicit downstream response.");
        return Task.FromResult((TResponse)result!);
    }
    public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest
    {
        Calls.Add(request); ct.ThrowIfCancellationRequested();
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
    public Task<object?> Send(object request, CancellationToken ct = default) => throw new NotSupportedException();
    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) => throw new NotSupportedException();
    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) => throw new NotSupportedException();
}
