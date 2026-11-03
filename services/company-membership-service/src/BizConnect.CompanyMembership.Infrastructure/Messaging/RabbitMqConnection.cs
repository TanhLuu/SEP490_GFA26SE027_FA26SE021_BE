using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public sealed class RabbitMqConnection(RabbitMqOptions options, IHostEnvironment environment) : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private IConnection? connection;
    public bool Configured => options.Valid(environment.EnvironmentName);

    public async Task<IChannel> OpenChannelAsync(CancellationToken ct)
    {
        if (!Configured)
            throw new InvalidOperationException("BROKER_NOT_CONFIGURED");
        await gate.WaitAsync(ct);
        try
        {
            if (connection is not { IsOpen: true })
            {
                if (connection is not null)
                    await connection.DisposeAsync();
                connection = await options.Factory().CreateConnectionAsync(ct);
            }

            return await connection.CreateChannelAsync(cancellationToken: ct);
        }
        finally
        {
            gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (connection is not null)
                await connection.DisposeAsync();
        }
        finally
        {
            gate.Release();
            gate.Dispose();
        }
    }
}
