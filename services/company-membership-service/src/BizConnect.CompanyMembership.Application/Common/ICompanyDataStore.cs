using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Common;
public interface ICompanyDataStore
{
    Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct);
    Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class;
    Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class;
    /// <summary>The same list when the associations holding the rows are already known, so no other one is read.</summary>
    Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, IReadOnlyCollection<Guid> tenants, CancellationToken ct)
        where T : class => ListAsync(predicate, ct);
    void Add<T>(T entity)
        where T : class;
    void Remove<T>(T entity)
        where T : class;
    void Touch(IVersionedEntity entity);
    Task SaveAsync(CancellationToken ct);
    /// <summary>Drops the entities read so far, so the next <see cref="FindAsync"/> returns what is stored now. For a
    /// background pass that handles many companies with one store; unsaved changes are lost.</summary>
    void Forget()
    {
    }

    Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct);
}
