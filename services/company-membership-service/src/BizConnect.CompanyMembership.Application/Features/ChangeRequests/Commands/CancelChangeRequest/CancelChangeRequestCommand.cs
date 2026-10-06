using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Commands.CancelChangeRequest;

public sealed record CancelChangeRequestCommand(Guid CompanyId, Guid MembershipId, Guid RequestId, VersionCommand Input) : ICommand<MembershipChangeRequest>;
