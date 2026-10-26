using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.API.Integration;

/// <summary>Reads existing service contracts using the caller's bearer, never a privileged machine identity.</summary>
public sealed class SupportTargetReader(HttpClient http, IHttpContextAccessor accessor, IConfiguration config,
    PlatformTenantDbContext db) : ISupportTargetReader
{
    private const int PageSize = 50;

    public async Task<SupportTargetPage> ListAsync(SupportTargetScope scope, int page, CancellationToken ct)
    {
        var kind = SupportRouting.ObjectType(scope.Category);
        if (kind == SupportObjectType.NONE) return new([], page, false);
        if (kind == SupportObjectType.SUBSCRIPTION)
        {
            var rows = await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == scope.TenantId)
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.SubscriptionId).Skip((page - 1) * PageSize).Take(PageSize + 1)
                .Select(x => new SupportTargetOption(x.SubscriptionId, x.PlanVersion.Plan.Name + " · " + x.StartsAt.ToString("yyyy-MM-dd")))
                .ToArrayAsync(ct);
            return new(rows.Take(PageSize).ToArray(), page, rows.Length > PageSize);
        }
        var (destination, path) = kind switch
        {
            SupportObjectType.MEMBERSHIP => ("Company", $"api/companies/{scope.CompanyId:D}/memberships"),
            SupportObjectType.MEMBERSHIP_APPLICATION => ("Company", $"api/companies/{scope.CompanyId:D}/membership-applications"),
            SupportObjectType.INVOICE => ("Billing", $"api/billing/invoices?tenantId={scope.TenantId ?? scope.RecipientTenantId:D}&sourceType={InvoiceSource(scope.Category)}&iamScopeType={(scope.CompanyId is null ? "TENANT" : "COMPANY")}"),
            SupportObjectType.EVENT => ("Community", $"api/tenants/{scope.RecipientTenantId:D}/events/available"),
            _ => throw new ApplicationValidationException("Unsupported related object type.")
        };
        using var json = await GetAsync(destination, path + (path.Contains('?') ? "&" : "?") + $"page={page}&pageSize={PageSize}", ct);
        var raw = json.RootElement.GetProperty("items").EnumerateArray().ToArray();
        var options = raw.Where(row => Matches(scope, kind, row, list: true))
            .Select(row => new SupportTargetOption(Id(row, kind), Display(row, kind))).ToArray();
        return new(options, page, raw.Length == PageSize);
    }

    public async Task EnsureAsync(SupportTargetScope scope, Guid objectId, bool receiver, CancellationToken ct)
    {
        var kind = SupportRouting.ObjectType(scope.Category);
        if (kind == SupportObjectType.SUBSCRIPTION)
        {
            if (!await db.TenantSubscriptions.AnyAsync(x => x.SubscriptionId == objectId && x.TenantId == scope.TenantId, ct))
                throw new NotFoundException("The related subscription was not found.");
            return;
        }
        var tenant = scope.TenantId ?? scope.RecipientTenantId;
        var (destination, path) = kind switch
        {
            SupportObjectType.INVOICE when receiver && scope.CompanyId is null => ("Billing", $"api/admin/billing/finance/invoices/{objectId:D}?iamScopeType=PLATFORM"),
            SupportObjectType.INVOICE => ("Billing", $"api/billing/invoices/{objectId:D}?tenantId={tenant:D}&iamScopeType={(scope.CompanyId is null || receiver ? "TENANT" : "COMPANY")}"),
            SupportObjectType.MEMBERSHIP when receiver => ("Company", $"api/association/tenants/{tenant:D}/memberships/{objectId:D}"),
            SupportObjectType.MEMBERSHIP => ("Company", $"api/companies/{scope.CompanyId:D}/memberships/{objectId:D}"),
            SupportObjectType.MEMBERSHIP_APPLICATION when receiver => ("Company", $"api/association/tenants/{tenant:D}/membership-applications/{objectId:D}"),
            SupportObjectType.MEMBERSHIP_APPLICATION => ("Company", $"api/membership-applications/{objectId:D}"),
            SupportObjectType.EVENT => ("Community", $"api/tenants/{tenant:D}/events/{objectId:D}"),
            _ => throw new ApplicationValidationException("Unsupported related object type.")
        };
        using var json = await GetAsync(destination, path, ct);
        var row = json.RootElement;
        if (kind == SupportObjectType.INVOICE)
        {
            row = row.GetProperty("invoice");
            if (row.TryGetProperty("invoice", out var inner)) row = inner;
        }
        if (kind == SupportObjectType.MEMBERSHIP_APPLICATION) row = row.GetProperty("application");
        if (Id(row, kind) != objectId || !Matches(scope, kind, row, list: false))
            throw new ForbiddenException("The related object is outside this support request's responsibility.");
    }

    private static bool Matches(SupportTargetScope scope, SupportObjectType kind, JsonElement row, bool list)
    {
        var tenant = scope.TenantId ?? scope.RecipientTenantId;
        if (kind == SupportObjectType.EVENT) return list || GuidValue(row, "tenantId") == tenant;
        if (GuidValue(row, "tenantId") != tenant) return false;
        if (kind == SupportObjectType.INVOICE)
        {
            if (Text(row, "sourceType") != InvoiceSource(scope.Category)) return false;
            return scope.CompanyId is { } company
                ? Text(row, "payerType") == "COMPANY" && GuidValue(row, "payerId") == company && Text(row, "payeeType") == "TENANT" && GuidValue(row, "payeeId") == tenant
                : Text(row, "payerType") == "TENANT" && GuidValue(row, "payerId") == tenant && Text(row, "payeeType") == "PLATFORM";
        }
        return GuidValue(row, "companyId") == scope.CompanyId;
    }

    private static string InvoiceSource(SupportCategory category) => category switch
    {
        SupportCategory.PLATFORM_SUBSCRIPTION_PAYMENT => "PLATFORM_SUBSCRIPTION",
        SupportCategory.MEMBERSHIP_FEE_PAYMENT => "MEMBERSHIP_FEE",
        SupportCategory.EVENT_FEE_PAYMENT => "EVENT_FEE",
        _ => throw new ApplicationValidationException("Invalid invoice category.")
    };
    private static Guid Id(JsonElement row, SupportObjectType kind) => row.GetProperty(kind switch
    {
        SupportObjectType.INVOICE => "invoiceId", SupportObjectType.MEMBERSHIP => "membershipId",
        SupportObjectType.MEMBERSHIP_APPLICATION => "applicationId", _ => "eventId"
    }).GetGuid();
    private static Guid? GuidValue(JsonElement row, string key) => row.TryGetProperty(key, out var value) && value.TryGetGuid(out var id) ? id : null;
    private static string Text(JsonElement row, string key) => row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    private static string Display(JsonElement row, SupportObjectType kind) => kind switch
    {
        SupportObjectType.INVOICE => Text(row, "invoiceNumber") + " · " + Text(row, "status"),
        SupportObjectType.EVENT => Text(row, "title"),
        _ => (Text(row, "packageName") is { Length: > 0 } package ? package : "Hồ sơ") + " · " + Text(row, "status") + " · " + Id(row, kind).ToString("N")[..8]
    };

    private async Task<JsonDocument> GetAsync(string destination, string path, CancellationToken ct)
    {
        if (!Uri.TryCreate(config[$"PlatformIntegration:{destination}BaseUrl"], UriKind.Absolute, out var root) ||
            root.Scheme != "https" || root.AbsolutePath != "/" || root.UserInfo.Length != 0 || root.Query.Length != 0 || root.Fragment.Length != 0)
            throw new ServiceUnavailableException("Support related-object lookup is not configured.");
        if (!AuthenticationHeaderValue.TryParse(accessor.HttpContext?.Request.Headers.Authorization, out var bearer) ||
            !string.Equals(bearer.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(bearer.Parameter))
            throw new ForbiddenException("An authenticated support actor is required.");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(root, path));
            request.Headers.Authorization = bearer;
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) throw new NotFoundException("The related object is no longer available.");
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new ForbiddenException("You do not have permission to open this related object.");
            if (!response.IsSuccessStatusCode) throw new ServiceUnavailableException("Support related-object lookup is unavailable.");
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        { throw new ServiceUnavailableException("Support related-object lookup is unavailable."); }
    }
}
