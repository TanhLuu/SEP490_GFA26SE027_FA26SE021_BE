using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Commands.SetMembershipTagActive;

public sealed record SetMembershipTagActiveCommand(Guid TenantId, Guid TagId, bool Active, VersionCommand Input) : ICommand<MembershipTag>;
