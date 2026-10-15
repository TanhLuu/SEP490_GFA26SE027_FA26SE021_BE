using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;

public sealed record ReissueTemporaryPasswordCommand(Guid AccountId, StaffScopeRequest Request) : ICommand<StaffAccountResult>;
