using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Staff.Commands.UpdateStaffEmail;

public sealed record UpdateStaffEmailCommand(Guid AccountId, UpdateStaffEmailRequest Request) : ICommand<StaffAccountResult>;
