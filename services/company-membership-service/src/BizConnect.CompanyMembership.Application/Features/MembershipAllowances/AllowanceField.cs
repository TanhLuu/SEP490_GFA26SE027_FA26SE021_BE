using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed record AllowanceField(string FieldName, string Name, string Description, string Unit, string Hint);
