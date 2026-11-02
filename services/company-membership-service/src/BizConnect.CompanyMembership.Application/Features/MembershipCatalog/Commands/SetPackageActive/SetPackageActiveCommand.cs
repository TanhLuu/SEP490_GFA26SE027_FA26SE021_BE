using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;

public sealed record SetPackageActiveCommand(Guid TenantId, Guid PackageId, bool Active) : ICommand<MembershipPackage>, ITenantMutation;
