using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
public sealed record SavePackageCommand(Guid TenantId, Guid? PackageId, PackageInput Input) : ICommand<MembershipPackage>, ITenantMutation;
