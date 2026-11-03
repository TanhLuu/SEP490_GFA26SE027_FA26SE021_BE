using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
public sealed record SetPackageActiveCommand(Guid TenantId, Guid PackageId, bool Active) : ICommand<MembershipPackageView>, ITenantMutation;
