using System.Linq.Expressions;
using System.Reflection;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.Tenancy;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;

/// <summary>Which associations hold a company's memberships, applications and invitations. A company belongs to a few
/// associations, so reading its rows must not open the schema of every association on the platform.</summary>
public static class CompanyTenants
{
    public static readonly TenantIndex Index = new("membership_company_tenants", "company_id");
    private static readonly Type[] Entities = [typeof(Membership), typeof(MembershipApplication), typeof(MembershipInvitation)];
    /// <summary>The tables whose rows feed the index; each is named after its entity.</summary>
    public static string[] Tables => Entities.Select(x => x.Name).ToArray();

    /// <summary>The company a predicate is limited to: <c>x.CompanyId == value</c> among its <c>&amp;&amp;</c> conditions.
    /// Null when it names none (or in a form not read here): the caller then visits every association.</summary>
    public static Guid? CompanyOf<T>(Expression<Func<T, bool>> predicate) => Entities.Contains(typeof(T)) ? Find(predicate.Body) : null;

    private static Guid? Find(Expression condition) => condition switch
    {
        BinaryExpression { NodeType: ExpressionType.AndAlso } both => Find(both.Left) ?? Find(both.Right),
        BinaryExpression { NodeType: ExpressionType.Equal } equal => Compared(equal.Left, equal.Right) ?? Compared(equal.Right, equal.Left),
        _ => null
    };

    private static Guid? Compared(Expression column, Expression value) =>
        column is MemberExpression { Member.Name: nameof(Membership.CompanyId), Expression: ParameterExpression } && Value(value) is Guid company ? company : null;

    /// <summary>A constant, or a variable or property captured by the lambda. Anything else is null.</summary>
    private static object? Value(Expression? expression) => expression switch
    {
        ConstantExpression constant => constant.Value,
        UnaryExpression { NodeType: ExpressionType.Convert } convert => Value(convert.Operand),
        MemberExpression { Expression: { } owner, Member: var member } when Value(owner) is { } instance => member switch
        {
            FieldInfo field => field.GetValue(instance),
            PropertyInfo property => property.GetValue(instance),
            _ => null
        },
        _ => null
    };
}
