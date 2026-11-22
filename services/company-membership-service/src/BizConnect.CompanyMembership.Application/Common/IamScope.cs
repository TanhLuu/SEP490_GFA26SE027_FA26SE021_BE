using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed record IamScope(string ScopeType, Guid? ScopeId, IReadOnlyList<IamRole> Roles);
