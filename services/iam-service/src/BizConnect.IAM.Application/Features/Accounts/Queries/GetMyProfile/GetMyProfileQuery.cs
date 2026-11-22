using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;

public sealed record GetMyProfileQuery(Guid AccountId) : IQuery<AccountProfile>;
