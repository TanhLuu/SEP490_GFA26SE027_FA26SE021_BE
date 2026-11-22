using BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
namespace BizConnect.InsightsAudit.Infrastructure.Messaging;
/// <summary>Renders queued report and audit exports every few seconds.</summary>
public sealed class ExportWorker(IServiceScopeFactory scopes,IConfiguration config,ILogger<ExportWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if(!config.GetValue("Exports:WorkerEnabled",true))return;
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(5));
        while(await timer.WaitForNextTickAsync(ct)) {
            try {using var scope=scopes.CreateScope();await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcessExportsCommand(), ct);}
            catch(OperationCanceledException)when(ct.IsCancellationRequested){return;}
            catch{log.LogWarning("Insights export worker could not complete its cycle.");}
        }
    }
}
