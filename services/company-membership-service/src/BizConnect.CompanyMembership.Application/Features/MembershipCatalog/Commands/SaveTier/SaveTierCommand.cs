using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveTier;

public sealed record SaveTierCommand(Guid TenantId, Guid? TierId, TierInput Input) : ICommand<MembershipTier>;
