using System.Linq.Expressions;

namespace BizConnect.CompanyMembership.Application.Common;
public interface ICompanyQueryStore
{
    Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class;
    Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct)
        where T : class;
}
