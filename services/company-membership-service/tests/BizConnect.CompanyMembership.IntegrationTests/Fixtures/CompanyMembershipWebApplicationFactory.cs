using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace BizConnect.CompanyMembership.IntegrationTests.Fixtures;

public sealed class CompanyMembershipWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    public TestBillingMembershipFeeClient BillingClient { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var connString = fixture.Container.GetConnectionString();
        var dummyKey = Convert.ToBase64String(new byte[32]);

        builder.UseSetting("ConnectionStrings:DefaultConnection", connString);
        builder.UseSetting("ConnectionStrings:DatabaseAdmin", connString);
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("RabbitMQ:Enabled", "false");
        builder.UseSetting("Redis:Cache:Enabled", "false");
        builder.UseSetting("Redis:Control:Enabled", "false");
        builder.UseSetting("PersonalData:CurrentKeyVersion", "v1");
        builder.UseSetting("PersonalData:Keys:v1", dummyKey);
        builder.UseSetting("PersonalData:IndexKey", dummyKey);

        builder.ConfigureTestServices(services =>
        {
            // Keep migrations and the existing seed startup, but no maintenance or external delivery jobs.
            foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<CompanyMembershipDbContext>)
                && x.ImplementationType?.Name != "CompanyMembershipSeedStartup").ToArray())
                services.Remove(descriptor);

            services.RemoveAll<IIamIdentity>();
            services.AddSingleton<IIamIdentity, TestIamIdentity>();

            services.RemoveAll<ITargetTenantValidation>();
            services.AddSingleton<ITargetTenantValidation, TestTargetTenantValidation>();

            services.RemoveAll<IPlatformMembershipQuota>();
            services.AddSingleton<IPlatformMembershipQuota, TestPlatformMembershipQuota>();

            services.RemoveAll<IBillingMembershipFeeClient>();
            services.AddSingleton<IBillingMembershipFeeClient>(BillingClient);

            services.RemoveAll<ICompanyOwnerLookup>();
            services.AddSingleton<ICompanyOwnerLookup, TestCompanyOwners>();

            services.RemoveAll<IDocumentStorage>();
            services.AddSingleton<IDocumentStorage, TestDocumentStorage>();
        });
    }
}
