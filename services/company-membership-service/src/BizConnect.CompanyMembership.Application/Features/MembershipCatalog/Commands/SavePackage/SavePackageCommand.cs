using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
public sealed record SavePackageCommand(Guid TenantId, Guid? PackageId, PackageInput Input) : ICommand<MembershipPackageView>, ITenantMutation;
