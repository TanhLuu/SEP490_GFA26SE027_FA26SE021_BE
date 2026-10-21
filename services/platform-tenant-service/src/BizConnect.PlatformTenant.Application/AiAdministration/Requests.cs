using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.AiAdministration;

public sealed record AiAdminQuery(AiAdminOperation Operation, Guid? TenantId, string Correlation, string? Code = null) : IRequest<object>;
public sealed record AiAdminCommand(AiAdminOperation Operation, string? Code, Guid? TenantId, object Body, string Correlation) : IRequest<object>;

public sealed class AiAdministrationService(ICurrentAccount account, ITenantRepository tenants, IAiAdministrationClient client, IAiAdministrationDeletionGuard deletionGuard)
{
    public async Task<object> ExecuteAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
    {
        if (!account.IsAuthenticated || !account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
        if (operation == AiAdminOperation.ResetCache)
        {
            if (body is not AiCacheResetRequest reset || reset.RequestId == Guid.Empty)
                throw new ApplicationValidationException("Invalid cache reset request.");
            if (account.AccountId is not { } actor || actor == Guid.Empty) throw new ForbiddenException("An authenticated administrator is required.");
            body = new AiCacheResetCommand(reset.RequestId, actor, tenant);
        }
        if (operation == AiAdminOperation.PutUsagePolicy)
        {
            if (body is not AiUsagePolicyRequest change || change.RequestId == Guid.Empty || change.ExpectedVersion < 0
                || (change.Configuration is null) == (change.RestoreVersion is null)
                || change.RestoreVersion is < 1)
                throw new ApplicationValidationException("Invalid AI usage policy request.");
            if (account.AccountId is not { } actor || actor == Guid.Empty) throw new ForbiddenException("An authenticated administrator is required.");
            if (change.Configuration is { } configuration)
            {
                if (configuration.AnswerStyle is not ("CONCISE" or "STANDARD" or "DETAILED")
                    || configuration.ChatOutputTokens is < 128 or > 4096
                    || configuration.SummaryOutputTokens is < 128 or > 4096
                    || configuration.MatchingOutputTokens is < 128 or > 2048
                    || configuration.EngagementOutputTokens is < 128 or > 4096
                    || configuration.ContextMaxChars is < 1024 or > 12000
                    || configuration.HistoryMaxChars is < 0 or > 8000
                    || configuration.CacheSeconds is < 30 or > 2592000
                    || configuration.MaxFailovers is < 0 or > 2
                    || configuration.SummaryOutputTokens < configuration.ChatOutputTokens)
                    throw new ApplicationValidationException("Invalid AI usage policy configuration.");
            }
            body = new AiUsagePolicyCommand(change.RequestId, actor, change.ExpectedVersion, change.Configuration, change.RestoreVersion);
        }
        if (operation == AiAdminOperation.ResetTokens)
        {
            if (body is not AiTokenResetRequest reset || reset.RequestId == Guid.Empty || reset.PeriodKind is not ("DAILY" or "MONTHLY" or "BOTH"))
                throw new ApplicationValidationException("Invalid token reset request.");
            if (account.AccountId is not { } actor || actor == Guid.Empty) throw new ForbiddenException("An authenticated administrator is required.");
            body = new AiTokenResetCommandBody(reset.PeriodKind, reset.RequestId, actor, tenant);
        }
        if (code is not null && !Regex.IsMatch(code, "^[A-Za-z0-9._:-]{1,64}$")) throw new ApplicationValidationException("Invalid AI code.");
        if (tenant is { } id && (id == Guid.Empty || await tenants.GetDetailsAsync(id, ct) is null))
            throw new NotFoundException("Association not found.");
        if (operation is AiAdminOperation.DeleteProvider or AiAdminOperation.DeleteModel)
        {
            var providerCode = operation == AiAdminOperation.DeleteProvider ? code! : (body as AiModelConnectionRequest)?.ProviderCode;
            if (providerCode is null || !Regex.IsMatch(providerCode, "^[A-Za-z0-9._:-]{1,64}$"))
                throw new ApplicationValidationException("Invalid AI provider code.");
            if (await deletionGuard.IsReferencedAsync(providerCode, operation == AiAdminOperation.DeleteModel ? code : null, ct))
                throw new AiAdministrationFailure(409, "AI_ADMIN_PACKAGE_REFERENCE");
        }
        return await client.SendAsync(operation, code, tenant, body, correlation, ct);
    }
}
public sealed record AiEntitlementResyncCommand(Guid? TenantId) : IRequest<AiEntitlementResyncResponse>;

/// <summary>Super Admin "sync now": pushes current AI entitlements without waiting for the background cycle.</summary>
public sealed class AiEntitlementResyncHandler(ICurrentAccount account, ITenantRepository tenants,
    Tenants.IAiEntitlementSource source, Tenants.IAiEntitlementClient client, Tenants.AiEntitlementSync sync)
    : IRequestHandler<AiEntitlementResyncCommand, AiEntitlementResyncResponse>
{
    public async Task<AiEntitlementResyncResponse> Handle(AiEntitlementResyncCommand command, CancellationToken ct)
    {
        if (!account.IsAuthenticated || !account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
        if (command.TenantId is { } id && (id == Guid.Empty || await tenants.GetDetailsAsync(id, ct) is null))
            throw new NotFoundException("Association not found.");
        try
        {
            if (command.TenantId is { } tenant)
            {
                await client.SendAsync(await source.EvaluateAsync(tenant, ct), ct);
                return new(1);
            }
            var sent = 0;
            var failed = 0;
            Guid? after = null;
            do
            {
                var page = await sync.RunAsync(after, 100, 100, ct);
                sent += page.Sent;
                failed += page.Failed;
                after = page.NextTenant;
            } while (after is not null);
            return new(sent, failed);
        }
        catch (InvalidOperationException e) when (e.Message == "AI_SYNC_NOT_CONFIGURED")
        { throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED"); }
        catch (Exception e) when (e is not OperationCanceledException and not NotFoundException and not AiAdministrationFailure)
        { throw new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE"); }
    }
}

public sealed class AiAdminQueryHandler(AiAdministrationService service) : IRequestHandler<AiAdminQuery, object>
{
    public Task<object> Handle(AiAdminQuery query, CancellationToken ct) => service.ExecuteAsync(query.Operation, query.Code, query.TenantId, null, query.Correlation, ct);
}
public sealed class AiAdminCommandHandler(AiAdministrationService service) : IRequestHandler<AiAdminCommand, object>
{
    public Task<object> Handle(AiAdminCommand command, CancellationToken ct) => service.ExecuteAsync(command.Operation, command.Code, command.TenantId, command.Body, command.Correlation, ct);
}
