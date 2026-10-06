using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.CreateChangeRequest;

public sealed record CreateChangeRequestCommand(Guid CompanyId, Guid MembershipId, ChangeRequestInput Input) : ICommand<MembershipChangeRequest>;
