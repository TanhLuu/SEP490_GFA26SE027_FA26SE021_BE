using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.IntegrationTests.Common;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Features.PayoutAccounts;

[Trait("Flow", "MF01")]
public sealed class PayoutAccountReviewTests(PostgreSqlFixture fixture) : BillingIntegrationTestBase(fixture)
{
    private const string Reviews = "/api/admin/billing/payout-account-requests";
    private readonly Guid tenant = Guid.NewGuid();

    [Fact]
    public async Task SubmittedAccount_ReceivesOnlyAfterApproval_AndStopsWhileLocked()
    {
        var request = await SubmitAsync();
        Assert.Equal((ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING), await StateAsync(request.Id));
        Assert.Empty(Factory.ReceivingAccounts.RegisteredMerchants);

        AsSuperAdmin();
        var approved = await DecideAsync(request.Id, "approve", request.Version);
        Assert.Equal((ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED), await StateAsync(request.Id));
        Assert.Equal(TestPayOsSecretResolver.DefaultClientId, Assert.Single(Factory.ReceivingAccounts.RegisteredMerchants));

        var locked = await DecideAsync(request.Id, "lock", approved);
        Assert.Equal((ActiveStatus.INACTIVE, PayoutReviewStatus.APPROVED), await StateAsync(request.Id));
        await DecideAsync(request.Id, "unlock", locked);
        Assert.Equal((ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED), await StateAsync(request.Id));
    }

    [Fact]
    public async Task RefusedAccount_NeedsAReason_AndNeverReceives()
    {
        var request = await SubmitAsync();
        AsSuperAdmin();
        using var silent = await Client.PostAsJsonAsync($"{Reviews}/{request.Id}/reject", new { expectedVersion = request.Version });
        Assert.Equal(HttpStatusCode.BadRequest, silent.StatusCode);
        Assert.Equal((ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING), await StateAsync(request.Id));

        await DecideAsync(request.Id, "reject", request.Version, "Tên chủ tài khoản không phải của hiệp hội");
        Assert.Equal((ActiveStatus.INACTIVE, PayoutReviewStatus.REJECTED), await StateAsync(request.Id));
        Assert.Empty(Factory.ReceivingAccounts.RegisteredMerchants);
    }

    [Fact]
    public async Task AccountIsNotSaved_WithoutThePasswordProof()
    {
        AsAssociationAdmin();
        using var response = await SaveAsync(null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var scope = Factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>().PayoutAccounts.ToListAsync());
    }

    private void AsAssociationAdmin() => AuthenticateAs(new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant));
    private void AsSuperAdmin() => AuthenticateAs(new BillingIdentity(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));

    private Task<HttpResponseMessage> SaveAsync(string? proof) => Client.PutAsJsonAsync($"/api/billing/payout-account?tenantId={tenant}", new
    {
        merchantId = TestPayOsSecretResolver.DefaultClientId, apiKey = TestPayOsSecretResolver.DefaultApiKey, checksumKey = TestPayOsSecretResolver.DefaultChecksumKey,
        bankBin = "970405", bankName = "Agribank", accountNumber = "1234567890", accountHolder = "HIEP HOI THU NGHIEM", stepUpToken = proof
    });

    private async Task<(Guid Id, Guid Version)> SubmitAsync()
    {
        AsAssociationAdmin();
        using var response = await SaveAsync(TestReceivingAccountServices.Proof);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        using var json = JsonDocument.Parse(body);
        var request = json.RootElement.GetProperty("request");
        return (request.GetProperty("payoutAccountId").GetGuid(), request.GetProperty("version").GetGuid());
    }

    private async Task<Guid> DecideAsync(Guid id, string decision, Guid version, string? reason = null)
    {
        using var response = await Client.PostAsJsonAsync($"{Reviews}/{id}/{decision}",
            reason is null ? new { expectedVersion = version } : (object)new { expectedVersion = version, reason });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("version").GetGuid();
    }

    private async Task<(ActiveStatus, PayoutReviewStatus)> StateAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");
        var account = await db.PayoutAccounts.AsNoTracking().SingleAsync(x => x.PayoutAccountId == id);
        return (account.Status, account.ReviewStatus);
    }
}
