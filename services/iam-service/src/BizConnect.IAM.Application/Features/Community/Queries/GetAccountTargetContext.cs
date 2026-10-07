using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;
namespace BizConnect.IAM.Application.Features.Community.Queries;
public sealed record AccountTargetContext(Guid TenantId, Guid AccountId, bool IsUsable, bool TenantScoped, Guid? CompanyId);
public interface ICommunityAccountReader { Task<AccountTargetContext> ReadAsync(Guid tenant, Guid account, CancellationToken ct); Task<AccountTargetBatch> BatchAsync(Guid tenant, IReadOnlyList<Guid> accounts, CancellationToken ct); }
public sealed record GetAccountTargetContextQuery(Guid TenantId, Guid AccountId) : IQuery<AccountTargetContext>;
public sealed class GetAccountTargetContextQueryHandler(ICommunityAccountReader reader) : IRequestHandler<GetAccountTargetContextQuery, AccountTargetContext>
{ public Task<AccountTargetContext> Handle(GetAccountTargetContextQuery q, CancellationToken ct) => reader.ReadAsync(q.TenantId, q.AccountId, ct); }

public sealed record AccountTargetBatch(Guid TenantId, IReadOnlyList<AccountTargetContext> Accounts);
public sealed record GetAccountTargetBatchQuery(Guid TenantId, IReadOnlyList<Guid> Accounts) : IQuery<AccountTargetBatch>;
public sealed class GetAccountTargetBatchQueryHandler(ICommunityAccountReader reader) : IRequestHandler<GetAccountTargetBatchQuery, AccountTargetBatch>
{ public Task<AccountTargetBatch> Handle(GetAccountTargetBatchQuery q, CancellationToken ct) => reader.BatchAsync(q.TenantId, q.Accounts, ct); }
