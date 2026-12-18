using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.ApproveTenantChangeRequest;
public sealed class ApproveTenantChangeRequestCommandHandler(ITenantChangeRequestStore repository, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<ApproveTenantChangeRequestCommand, TenantChangeRequestView>
{
    public Task<TenantChangeRequestView> Handle(ApproveTenantChangeRequestCommand message, CancellationToken ct)
    {
        Guid requestId = message.requestId;
        TenantChangeDecision input = message.input;
        return DecideAsync(requestId, input, async (request, unit, now) =>
        {
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            await RequireFreeTaxIdAsync(request, unit);
            var profile = unit.Profile;
            void Record(string field, string? oldValue, string? newValue)
            {
                if (oldValue == newValue)
                    return;
                unit.Add(new TenantProfileChange { ChangeId = Guid.NewGuid(), TenantId = request.TenantId, Field = field, OldValue = oldValue, NewValue = newValue, Source = TenantProfileChangeSource.REQUEST_APPROVED, RequestId = request.RequestId, ChangedByAccountId = Actor, ChangedAt = now });
            }

            if (request.ProposedLegalName is { } legal)
            {
                Record("LEGAL_NAME", unit.Tenant.LegalName, legal);
                unit.Tenant.ChangeLegalName(legal, now);
            }

            if (request.ProposedTaxId is { } taxId)
            {
                Record("TAX_ID", unit.Tenant.TaxId, taxId);
                unit.Tenant.ChangeTaxId(taxId, now);
            }

            Record("DISPLAY_NAME", profile.DisplayName, request.ProposedDisplayName ?? profile.DisplayName);
            Record("SHORT_NAME", profile.ShortName, request.ProposedShortName ?? profile.ShortName);
            Record("CONTACT_EMAIL", profile.ContactEmail, request.ProposedContactEmail ?? profile.ContactEmail);
            Record("CONTACT_PHONE", profile.ContactPhone, request.ProposedContactPhone ?? profile.ContactPhone);
            Record("ADDRESS", profile.AddressText, request.ProposedAddressText ?? profile.AddressText);
            profile.Update(request.ProposedDisplayName ?? profile.DisplayName, request.ProposedShortName ?? profile.ShortName, profile.Description, request.ProposedContactEmail ?? profile.ContactEmail, request.ProposedContactPhone ?? profile.ContactPhone, request.ProposedAddressText ?? profile.AddressText, now);
            request.Status = APPROVED;
            request.DecisionReason = Clean(input.Reason, 2000);
            unit.Add(TenantChangeNotice.Create(request, now));
        }, ct);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    // ---------- Shared ----------
    private async Task<TenantChangeRequestView> DecideAsync(Guid requestId, TenantChangeDecision input, Func<TenantChangeRequest, ITenantChangeUnit, DateTimeOffset, Task> decide, CancellationToken ct)
    {
        Platform();
        var located = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        return await WriteAsync(located.TenantId, false, async unit =>
        {
            var request = await unit.RequestAsync(requestId) ?? throw new NotFoundException("Change request was not found.");
            CheckVersion(request, input.Version);
            var now = clock.GetUtcNow();
            await decide(request, unit, now);
            request.DecidedByAccountId = Actor;
            if (request.Status is APPROVED or REJECTED)
                request.DecidedAt = now;
            Touch(request);
            return request;
        }, ct);
    }

    private async Task<TenantChangeRequestView> WriteAsync(Guid tenantId, bool requireOperational, Func<ITenantChangeUnit, Task<TenantChangeRequest>> work, CancellationToken ct)
    {
        var request = await repository.WriteAsync(tenantId, () => requireOperational ? operational.EnsureAsync(tenantId, clock.GetUtcNow(), ct) : Task.CompletedTask, unit =>
        {
            if (unit is null)
                throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (unit.Profile is null)
                throw new NotFoundException("Tenant profile was not found.");
            return work(unit);
        }, ct);
        return new(request, await repository.CurrentAsync(tenantId, tenant => TenantChangeReadRules.Current(tenantId, tenant), ct), await repository.AttachmentsAsync(request, ct));
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }

    private void Touch(TenantChangeRequest request)
    {
        request.UpdatedAt = clock.GetUtcNow();
        request.Version++;
    }
}
