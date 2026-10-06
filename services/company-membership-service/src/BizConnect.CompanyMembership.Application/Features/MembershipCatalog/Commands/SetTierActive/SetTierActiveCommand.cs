using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetTierActive;

public sealed record SetTierActiveCommand(Guid TenantId, Guid TierId, bool Active) : ICommand<MembershipTier>;
