using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed record PackageChangeWarning(string FieldName, string Name, long Used, long TargetLimit);
