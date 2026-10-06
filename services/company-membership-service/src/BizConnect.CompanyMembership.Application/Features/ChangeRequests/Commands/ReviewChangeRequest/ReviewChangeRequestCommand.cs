using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.ReviewChangeRequest;

public sealed record ReviewChangeRequestCommand(Guid TenantId, Guid MembershipId, Guid RequestId, bool Approve, MembershipActionInput Input) : ICommand<MembershipChangeRequest>;
