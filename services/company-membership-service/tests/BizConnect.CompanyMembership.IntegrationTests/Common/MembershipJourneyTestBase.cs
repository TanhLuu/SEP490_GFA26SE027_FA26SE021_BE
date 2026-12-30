using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Common;

/// <summary>The steps from a new company to a paying member, each through the same API the web and the mobile app call.</summary>
public abstract class MembershipJourneyTestBase(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    protected const string TaxId = "0100109106";
    protected string AsAdmin(Guid tenant) => As(TestIamIdentity.RegisterAssociationAdmin(tenant));
    protected string AsOwner(Guid company) => As(TestIamIdentity.RegisterBusinessOwner(company));
    protected string AsSuperAdmin() => As(TestIamIdentity.Register(new(Guid.NewGuid(), true),
        (type, id) => new(type, id, type == "PLATFORM" ? [new("SUPER_ADMIN", "SYSTEM")] : [])));

    protected string As(string token)
    {
        AuthenticateAs(token);
        return token;
    }

    protected async Task<JsonElement> PostAsync(string path, object? body = null) => await ReadAsync(await Client.PostAsJsonAsync(path, body ?? new { }));

    protected static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {response.RequestMessage?.RequestUri}: {body}");
            return JsonSerializer.Deserialize<JsonElement>(body);
        }
    }

    protected static MultipartFormDataContent Certificate(long version)
    {
        var file = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.7 integration"));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new()
        {
            { new StringContent(version.ToString()), "Version" },
            { new StringContent("BUSINESS_REGISTRATION_CERTIFICATE"), "DocumentType" },
            { file, "File", "giay-chung-nhan.pdf" }
        };
    }

    /// <summary>An active company whose registration the platform has approved.</summary>
    protected async Task<Guid> SeedVerifiedCompanyAsync()
    {
        var company = Guid.NewGuid();
        await SeedCompanyAsync(company);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var now = DateTimeOffset.UtcNow;
        // Approval stamps the company as verified, the same as the real registration flow.
        (await db.Companies.FindAsync(company))!.VerifiedAt = now;
        db.Set<BusinessRegistration>().Add(new()
        {
            RegistrationId = Guid.NewGuid(), CompanyId = company, ApplicantAccountId = Guid.NewGuid(),
            Status = BusinessRegistrationStatus.APPROVED, CreatedAt = now, UpdatedAt = now, Version = 1
        });
        await db.SaveChangesAsync();
        return company;
    }

    /// <summary>The company applies and the association approves; the member still has to pay.</summary>
    protected async Task<Guid> JoinAsync(Guid tenant, Guid company)
    {
        AsOwner(company);
        var application = (await PostAsync($"/api/companies/{company}/membership-applications", new { tenantId = tenant })).GetProperty("application");
        AsAdmin(tenant);
        var approved = await PostAsync($"/api/association/tenants/{tenant}/membership-applications/{application.GetProperty("applicationId").GetGuid()}/approve",
            new { version = application.GetProperty("version").GetInt64() });
        return approved.GetProperty("membership").GetProperty("membershipId").GetGuid();
    }

    /// <summary>Buys (or renews, or changes) the plan and lets Billing confirm the payment.</summary>
    protected async Task<Guid> BuyAsync(Guid company, Guid membership, string action, object body)
    {
        AsOwner(company);
        var result = await PostAsync($"/api/companies/{company}/memberships/{membership}/package-subscriptions{action}", body);
        Assert.Equal("PROVISIONED", result.GetProperty("invoiceProvisioningStatus").GetString());
        return result.GetProperty("purchase").GetProperty("subscription").GetProperty("subscriptionId").GetGuid();
    }

    protected async Task<BillingInvoiceEvent> PayAsync(Guid purchase)
    {
        var invoice = Factory.BillingClient.Pay(purchase);
        var now = DateTimeOffset.UtcNow;
        var payload = new InvoiceStatusChangedV1(invoice.InvoiceId, invoice.SourceType, invoice.SourceId, invoice.TenantId, invoice.PayerType,
            invoice.PayerId, invoice.PayeeType, invoice.PayeeId, "ISSUED", "PAID", now);
        var message = new BillingInvoiceEvent(Guid.NewGuid(), MembershipBillingRules.StatusChanged, 1,
            JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), now);
        await DeliverAsync(message);
        return message;
    }

    protected async Task DeliverAsync(BillingInvoiceEvent message)
    {
        using var scope = Factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new BillingStatusHandleVerifiedBillingCommand(message));
        Assert.True(result.Processed, result.ToString());
    }

    protected Task<Membership> MembershipAsync(Guid tenant, Guid membership) =>
        ReadAsync(tenant, db => db.Memberships.AsNoTracking().SingleAsync(x => x.MembershipId == membership));

    protected Task<List<MembershipPackageSubscription>> TermsAsync(Guid tenant, Guid membership) =>
        ReadAsync(tenant, db => db.MembershipPackageSubscriptions.AsNoTracking().Where(x => x.MembershipId == membership).OrderBy(x => x.CreatedAt).ToListAsync());

    protected async Task<T> ReadAsync<T>(Guid tenant, Func<CompanyMembershipDbContext, Task<T>> read)
    {
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>());
    }
}
