using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public interface IIamIdentity
{
    Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct);
    Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct);
    /// <summary>Whether the caller already holds an active BUSINESS_OWNER assignment for some company.</summary>
    /// <remarks>Refuses with ACCOUNT_ADMINISTERS_ASSOCIATION when the account administers an association.</remarks>
    Task<bool> HasCompanyAccessAsync(string bearer, CancellationToken ct);
}
