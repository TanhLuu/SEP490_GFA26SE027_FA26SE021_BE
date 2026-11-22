using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;

public sealed record GetStaffAccountQuery(Guid AccountId, StaffScopeRequest Scope) : IQuery<StaffAccountDetail>;
