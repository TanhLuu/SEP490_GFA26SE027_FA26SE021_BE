using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
/// <summary>The caller's live IAM role in a scope and that role's effective permissions.</summary>
public sealed record IamScope(string ScopeType, Guid? ScopeId, IReadOnlyList<IamRole> Roles, IReadOnlyList<string>? Permissions = null);
