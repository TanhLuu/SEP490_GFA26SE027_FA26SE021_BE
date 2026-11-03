using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.AiAdmin;
public sealed class AiAdminCommandHandler(ICurrentAccount account, ITenantStore tenants, IAiAdministrationClient client, IAiAdministrationDeletionGuard deletionGuard, BizConnect.PlatformTenant.Application.Features.TenantUsage.ITenantLiveUsageReader? liveUsage = null) : IRequestHandler<AiAdminCommand, object>
{
    public async Task<object> Handle(AiAdminCommand message, CancellationToken token)
    {
        AiAdminOperation operation = message.Operation;
        string? code = message.Code;
        Guid? tenant = message.TenantId;
        object? body = message.Body;
        string correlation = message.Correlation;
        CancellationToken ct = token;
        if (!account.IsAuthenticated || !account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
        if (operation == AiAdminOperation.PutUsagePolicy)
        {
            if (body is not AiUsagePolicyRequest { Configuration: { } configuration } change || change.RequestId == Guid.Empty || change.ExpectedVersion < 0)
                throw new ApplicationValidationException("Invalid AI usage policy request.");
            if (account.AccountId is not { } actor || actor == Guid.Empty)
                throw new ForbiddenException("An authenticated administrator is required.");
            body = new AiUsagePolicyCommand(change.RequestId, actor, change.ExpectedVersion, configuration);
        }

        if (code is not null && !Regex.IsMatch(code, "^[A-Za-z0-9._:-]{1,64}$"))
            throw new ApplicationValidationException("Invalid AI code.");
        if (tenant is { } id && (id == Guid.Empty || await tenants.GetDetailsAsync(id, ct)is null))
            throw new NotFoundException("Association not found.");
        if (operation is AiAdminOperation.DeleteProvider or AiAdminOperation.DeleteModel)
        {
            var providerCode = operation == AiAdminOperation.DeleteProvider ? code! : (body as AiModelConnectionRequest)?.ProviderCode;
            if (providerCode is null || !Regex.IsMatch(providerCode, "^[A-Za-z0-9._:-]{1,64}$"))
                throw new ApplicationValidationException("Invalid AI provider code.");
            if (await deletionGuard.IsReferencedAsync(providerCode, operation == AiAdminOperation.DeleteModel ? code : null, ct))
                throw new AiAdministrationFailure(409, "AI_ADMIN_PACKAGE_REFERENCE");
        }

        var result = await client.SendAsync(operation, code, tenant, body, correlation, ct);
        if (result is AiTenantUsage usage && tenant is { } tenantId)
        {
            if (liveUsage is null)
                throw new AiAdministrationFailure(503, "AI_USAGE_UNAVAILABLE");
            result = usage with
            {
                ChatQuestionsUsed = (await liveUsage.ReadAsync(tenantId, ct)).ChatQuestionsUsed
            };
        }

        return result;
    }
}
