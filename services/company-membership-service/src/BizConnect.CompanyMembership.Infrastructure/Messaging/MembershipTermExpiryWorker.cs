using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Commands.AdvanceMembershipTerms;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public sealed class MembershipTermExpiryWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants, ILogger<MembershipTermExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Commands.AdvanceMembershipTerms.AdvanceMembershipTermsCommand(), stoppingToken);
                }, () => logger.LogWarning("MembershipTermExpiryWorker cycle failed for one association; the next cycle retries."), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Membership term expiry unavailable; next cycle retries.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
