using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;

public sealed record ConfirmMfaEnrollmentCommand(MfaEnrollConfirmRequest Request) : ICommand<MfaEnrollmentResult>;
