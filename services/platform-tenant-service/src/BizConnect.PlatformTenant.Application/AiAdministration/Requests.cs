using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.AiAdministration;

public sealed record AiAdminQuery(AiAdminOperation Operation, Guid? TenantId, string Correlation) : IRequest<object>;
public sealed record AiAdminCommand(AiAdminOperation Operation, string? Code, Guid? TenantId, object Body, string Correlation) : IRequest<object>;

public sealed class AiAdministrationService(ICurrentAccount account, ITenantRepository tenants, IAiAdministrationClient client, IAiAdministrationDeletionGuard deletionGuard)
{
    public async Task<object> ExecuteAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
    {
        if (!account.IsAuthenticated || !account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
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
public sealed class AiAdminQueryHandler(AiAdministrationService service) : IRequestHandler<AiAdminQuery, object>
{
    public Task<object> Handle(AiAdminQuery query, CancellationToken ct) => service.ExecuteAsync(query.Operation, null, query.TenantId, null, query.Correlation, ct);
}
public sealed class AiAdminCommandHandler(AiAdministrationService service) : IRequestHandler<AiAdminCommand, object>
{
    public Task<object> Handle(AiAdminCommand command, CancellationToken ct) => service.ExecuteAsync(command.Operation, command.Code, command.TenantId, command.Body, command.Correlation, ct);
}
