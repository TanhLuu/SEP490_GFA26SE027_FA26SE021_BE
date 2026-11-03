using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Common;
public interface ICompanyDataStore
{
    Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct);
    Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class;
    Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class;
    void Add<T>(T entity)
        where T : class;
    void Remove<T>(T entity)
        where T : class;
    void Touch(IVersionedEntity entity);
    Task SaveAsync(CancellationToken ct);
    Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct);
}
