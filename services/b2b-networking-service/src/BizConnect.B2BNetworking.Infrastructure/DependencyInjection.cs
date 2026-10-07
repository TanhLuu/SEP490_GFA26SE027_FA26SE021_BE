using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        if (new NpgsqlConnectionStringBuilder(connectionString).Database != "b2b_networking_db")
            throw new InvalidOperationException("B2B must use its exclusively owned b2b_networking_db.");
        services.AddDbContext<B2BNetworkingDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IProjectionRepository, ProjectionRepository>();
        services.AddScoped<IIntegrationEventProcessor, IntegrationEventProcessor>();
        services.AddScoped<ICompanyDirectoryRepository, CompanyDirectoryRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<Application.BusinessNeeds.IBusinessNeedRepository, BusinessNeedRepository>();
        services.AddScoped<Application.BusinessNeeds.IBusinessNeedUnitOfWork, BusinessNeedUnitOfWork>();
        services.AddScoped<Application.Opportunities.IOpportunityRepository, OpportunityRepository>();
        services.AddScoped<Application.Opportunities.IOpportunityUnitOfWork, OpportunityUnitOfWork>();
        services.AddScoped<Application.Networking.INetworkingRepository, NetworkingRepository>();
        services.AddScoped<Application.Networking.INetworkingUnitOfWork, NetworkingUnitOfWork>();
        services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("b2b_database", tags: ["ready"]);
        return services;
    }
}

