using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ChangeStaffRole;

public sealed record ChangeStaffRoleCommand(Guid AccountId, ChangeStaffRoleRequest Request) : ICommand<AssignmentView>;
