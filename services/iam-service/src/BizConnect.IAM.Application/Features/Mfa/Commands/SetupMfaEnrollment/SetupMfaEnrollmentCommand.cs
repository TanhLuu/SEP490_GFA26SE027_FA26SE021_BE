using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;

public sealed record SetupMfaEnrollmentCommand(MfaEnrollRequest Request) : ICommand<MfaSetupResult>;
