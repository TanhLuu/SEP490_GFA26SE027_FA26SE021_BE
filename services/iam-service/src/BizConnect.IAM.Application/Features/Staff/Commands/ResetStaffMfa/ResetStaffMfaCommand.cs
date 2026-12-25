using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ResetStaffMfa;

public sealed record ResetStaffMfaCommand(Guid AccountId, ResetStaffMfaRequest Request) : ICommand<StaffAccountResult>;
