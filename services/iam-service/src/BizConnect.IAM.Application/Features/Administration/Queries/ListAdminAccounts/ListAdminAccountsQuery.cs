using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;

public sealed record ListAdminAccountsQuery(string? Search, AccountStatus? Status, AccountCreationSource? CreationSource, bool? EmailVerified, int PageNumber, int PageSize) : IQuery<Page<AdminAccountView>>;
