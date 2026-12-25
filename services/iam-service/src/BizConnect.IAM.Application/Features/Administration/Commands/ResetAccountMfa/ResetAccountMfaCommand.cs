using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ResetAccountMfa;

public sealed record ResetAccountMfaCommand(Guid AccountId, AdminActionRequest Request) : ICommand<MfaResetResult>;
