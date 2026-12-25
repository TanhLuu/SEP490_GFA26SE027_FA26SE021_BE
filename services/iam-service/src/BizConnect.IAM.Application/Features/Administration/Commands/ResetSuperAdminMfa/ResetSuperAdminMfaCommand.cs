using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ResetSuperAdminMfa;

/// <summary>Operator-only recovery run on the server: removes the second factor of the named Super Admin.</summary>
public sealed record ResetSuperAdminMfaCommand(string Email) : ICommand<Unit>;
