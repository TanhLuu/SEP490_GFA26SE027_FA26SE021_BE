using BizConnect.BillingPayment.Application.IntegrationEvents;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
// One long-lived native connection. The gate protects channel/connection creation,
// not business claims: PostgreSQL SKIP LOCKED remains the cross-instance authority.
public sealed class RabbitMqConnection(RabbitMqOptions options, IHostEnvironment environment) : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private IConnection? connection;
    public bool Configured => options.Valid(environment.EnvironmentName);

    public async Task<IChannel> OpenChannelAsync(bool confirms, CancellationToken ct)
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

            return await connection.CreateChannelAsync(new CreateChannelOptions(confirms, confirms), ct);
        }
        finally
        {
            gate.Release();
        }
    }

    public static async Task DeclareExchangesAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(RabbitMqOptions.EventExchange, ExchangeType.Topic, true, false, cancellationToken: ct);
        await channel.ExchangeDeclareAsync(RabbitMqOptions.DeadLetterExchange, ExchangeType.Topic, true, false, cancellationToken: ct);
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

public sealed class RabbitMqEventTransport(RabbitMqConnection connection, RabbitMqOptions options) : IEventTransport, IAsyncDisposable
{
    private readonly SemaphoreSlim publishGate = new(1, 1);
    private IChannel? publisher;
    public bool Configured => connection.Configured;

    public async Task<bool> ReadyAsync(CancellationToken ct)
    {
        if (!Configured)
            return false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            await using var probe = await connection.OpenChannelAsync(false, timeout.Token);
            await RabbitMqConnection.DeclareExchangesAsync(probe, timeout.Token);
            return true; // A fresh channel RPC proves reachability, not merely a cached IsOpen flag.
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static BasicProperties Properties(IntegrationEnvelope envelope, string authenticatedUser) => new()
    {
        MessageId = envelope.EventId.ToString("D"),
        Type = envelope.EventType,
        ContentType = "application/json",
        ContentEncoding = "utf-8",
        DeliveryMode = DeliveryModes.Persistent,
        Timestamp = new AmqpTimestamp(envelope.OccurredAt.ToUnixTimeSeconds()),
        UserId = authenticatedUser
    };
    public async Task<PublishOutcome> PublishAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        envelope.Validate();
        if (!Configured)
            return PublishOutcome.Unavailable;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        await publishGate.WaitAsync(timeout.Token);
        try
        {
            if (publisher is not { IsOpen: true })
            {
                if (publisher is not null)
                    await publisher.DisposeAsync();
                publisher = await connection.OpenChannelAsync(true, timeout.Token);
                await RabbitMqConnection.DeclareExchangesAsync(publisher, timeout.Token);
            }

            // v7 tracking awaits native confirms and throws PublishException on nack/basic.return.
            // mandatory prevents a broker ACK for an unroutable event becoming PUBLISHED.
            await publisher.BasicPublishAsync(RabbitMqOptions.EventExchange, envelope.EventType, true, Properties(envelope, options.UserName), JsonSerializer.SerializeToUtf8Bytes(envelope, IntegrationEnvelope.Json), timeout.Token);
            return PublishOutcome.Acknowledged;
        }
        catch (PublishException)
        {
            return PublishOutcome.Rejected;
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // A timed-out confirm is uncertain. Discard the channel, keep the same eventId for retry.
            if (publisher is not null)
            {
                try
                {
                    await publisher.DisposeAsync();
                }
                catch (Exception)
                {
                }

                publisher = null;
            }

            return PublishOutcome.Unavailable;
        }
        finally
        {
            publishGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await publishGate.WaitAsync();
        try
        {
            if (publisher is not null)
                await publisher.DisposeAsync();
        }
        finally
        {
            publishGate.Release();
            publishGate.Dispose();
        }
    }
}
