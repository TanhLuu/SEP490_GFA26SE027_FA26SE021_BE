using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Queries.GetAccountStatusHistory;

/// <summary>Administrator actions on one account (status changes, handover, forced sign-out), newest first.</summary>
public sealed record GetAccountStatusHistoryQuery(Guid AccountId) : IQuery<IReadOnlyList<AccountStatusHistoryEntry>>;
