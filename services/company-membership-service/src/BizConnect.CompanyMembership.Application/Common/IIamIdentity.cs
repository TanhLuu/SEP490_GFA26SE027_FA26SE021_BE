using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public interface IIamIdentity
{
    Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct);
    Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct);
}
