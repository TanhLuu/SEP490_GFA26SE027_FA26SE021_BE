using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
public sealed class AiAdministrationActions(ICurrentAccount account, ITenantStore tenants, IAiAdministrationClient client, IAiAdministrationDeletionGuard deletionGuard, ITenantLiveUsageReader? liveUsage = null)
{
    public async Task<object> ExecuteAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
    {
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

        if (operation == AiAdminOperation.TrainEngagementModel)
        {
            if (body is not AiEngagementTrainRequest train || train.Source is not ("SYNTHETIC" or "CSV" or "OBSERVED")
                || (train.Source != "SYNTHETIC") != !string.IsNullOrWhiteSpace(train.Csv))
                throw new ApplicationValidationException("Invalid classifier training request.");
            if (account.AccountId is not { } trainer || trainer == Guid.Empty)
                throw new ForbiddenException("An authenticated administrator is required.");
            body = new AiEngagementTrainCommand(train.Source, trainer, train.Activate, train.Parameters ?? new(), train.Source != "SYNTHETIC" ? train.Csv : null);
        }
        if (operation is AiAdminOperation.ActivateEngagementModel or AiAdminOperation.SetEngagementModelThreshold && !Guid.TryParse(code, out _))
            throw new ApplicationValidationException("Invalid classifier id.");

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
