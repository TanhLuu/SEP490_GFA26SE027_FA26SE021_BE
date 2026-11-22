using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;

public sealed record GetMfaStatusQuery(Guid AccountId, Guid SessionId) : IQuery<MfaStatus>;
