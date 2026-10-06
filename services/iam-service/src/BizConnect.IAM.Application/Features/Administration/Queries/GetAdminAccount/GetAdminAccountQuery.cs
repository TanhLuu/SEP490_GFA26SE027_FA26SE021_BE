using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;

public sealed record GetAdminAccountQuery(Guid AccountId) : IQuery<AdminAccountDetail>;
