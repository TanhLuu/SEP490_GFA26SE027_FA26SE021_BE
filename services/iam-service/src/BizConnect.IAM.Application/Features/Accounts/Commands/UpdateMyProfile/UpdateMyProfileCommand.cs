using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;

public sealed record UpdateMyProfileCommand(Guid AccountId, UpdateProfileRequest Request) : ICommand<AccountProfile>;
