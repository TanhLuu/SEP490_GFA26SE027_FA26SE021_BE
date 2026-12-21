using System.Net;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.IntegrationTests.Common;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Features.Invoices;

public sealed class InvoiceRlsTests(PostgreSqlFixture fixture) : BillingIntegrationTestBase(fixture)
{
    [Fact]
    public async Task DatabaseSession_FiltersCrossTenantRows_WithoutApplicationPredicate()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var invoiceA = await SeedInvoiceAsync(tenantA);
        var invoiceB = await SeedInvoiceAsync(tenantB);
        await using var connection = new NpgsqlConnection(Factory.ApplicationConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        await using (var role = new NpgsqlCommand("SELECT rolsuper, rolbypassrls FROM pg_roles WHERE rolname=current_user", connection, transaction))
        await using (var reader = await role.ExecuteReaderAsync())
        {
            Assert.True(await reader.ReadAsync());
            Assert.False(reader.GetBoolean(0));
            Assert.False(reader.GetBoolean(1));
        }
        await using (var policy = new NpgsqlCommand("SELECT relrowsecurity, relforcerowsecurity FROM pg_class WHERE oid='\"Invoice\"'::regclass", connection, transaction))
        await using (var reader = await policy.ExecuteReaderAsync())
        {
            Assert.True(await reader.ReadAsync());
            Assert.True(reader.GetBoolean(0));
            Assert.True(reader.GetBoolean(1));
        }

        // The exact same SQL and physical connection are reused for both tenants.
        await SetTenantAsync(connection, transaction, tenantA);
        Assert.Equal(invoiceA.InvoiceId, Assert.Single(await ReadInvoiceIdsAsync(connection, transaction)));
        await SetTenantAsync(connection, transaction, tenantB);
        Assert.Equal(invoiceB.InvoiceId, Assert.Single(await ReadInvoiceIdsAsync(connection, transaction)));
    }

    [Fact]
    public async Task TenantSession_CannotMoveInvoiceIntoAnotherTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var invoice = await SeedInvoiceAsync(tenantA);
        await using var connection = new NpgsqlConnection(Factory.ApplicationConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await SetTenantAsync(connection, transaction, tenantA);
        await using var update = new NpgsqlCommand("UPDATE \"Invoice\" SET tenant_id=$1 WHERE invoice_id=$2", connection, transaction);
        update.Parameters.AddWithValue(tenantB);
        update.Parameters.AddWithValue(invoice.InvoiceId);

        var failure = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, failure.SqlState);
        await transaction.RollbackAsync();
        using var dataScope = TenantData.ForSystem();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        Assert.Equal(tenantA, (await db.Invoices.SingleAsync(x => x.InvoiceId == invoice.InvoiceId)).TenantId);
    }

    private static async Task SetTenantAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid tenant)
    {
        await using var command = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',true), set_config('app.tenant_id',$1,true)", connection, transaction);
        command.Parameters.AddWithValue(tenant.ToString("D"));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<List<Guid>> ReadInvoiceIdsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        await using var query = new NpgsqlCommand("SELECT invoice_id FROM \"Invoice\"", connection, transaction);
        await using var reader = await query.ExecuteReaderAsync();
        var ids = new List<Guid>();
        while (await reader.ReadAsync()) ids.Add(reader.GetGuid(0));
        return ids;
    }

    [Fact]
    public async Task AssociationAdmin_CannotReadInvoiceOfAnotherAssociation()
    {
        // Arrange
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var invoiceA = await SeedInvoiceAsync(tenantA, amount: 100000m);
        var invoiceB = await SeedInvoiceAsync(tenantB, amount: 200000m);

        // Authenticate as Association Admin of Tenant A
        AuthenticateAs(new BillingIdentity(
            AccountId: Guid.NewGuid(),
            RoleCode: "ASSOCIATION_ADMIN",
            RoleKind: "SYSTEM",
            ScopeType: "TENANT",
            ScopeId: tenantA));

        await AssertReadAsync(invoiceA.InvoiceId, tenantA, HttpStatusCode.OK);
        await AssertReadAsync(invoiceB.InvoiceId, tenantA, HttpStatusCode.NotFound);
        await AssertReadAsync(invoiceB.InvoiceId, tenantB, HttpStatusCode.Forbidden);
    }

    private async Task AssertReadAsync(Guid invoice, Guid tenant, HttpStatusCode expected)
    {
        using var response = await Client.GetAsync($"/api/billing/invoices/{invoice}?tenantId={tenant}");
        Assert.Equal(expected, response.StatusCode);
    }
}
