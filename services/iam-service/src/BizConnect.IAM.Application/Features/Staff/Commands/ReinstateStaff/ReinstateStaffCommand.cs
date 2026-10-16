using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;

public sealed record ReinstateStaffCommand(Guid AccountId, ReinstateStaffRequest Request) : ICommand<AssignmentView>;
