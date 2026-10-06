using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Commands.SaveMembershipTag;

public sealed record SaveMembershipTagCommand(Guid TenantId, Guid? TagId, MembershipTagInput Input) : ICommand<MembershipTag>;
