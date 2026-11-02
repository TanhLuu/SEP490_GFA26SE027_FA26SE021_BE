using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed record IamScope(string ScopeType, Guid? ScopeId, IReadOnlyList<IamRole> Roles);
