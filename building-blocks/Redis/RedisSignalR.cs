using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace BizConnect.Caching;

public static class RedisSignalR
{
    public static IServiceCollection AddBizConnectRedisBackplane(this IServiceCollection services,
        IConfiguration config, string environment, string application)
    {
        if (!config.GetValue("Redis:SignalR:Enabled", false)) return services;
        if (!config.GetValue("Redis:Control:Enabled", false) || string.IsNullOrWhiteSpace(config["Redis:Control:Connection"]))
            throw new InvalidOperationException("SignalR Redis backplane requires the control connection.");
        services.AddSignalR().AddStackExchangeRedis(config["Redis:Control:Connection"]!, options =>
        {
            options.Configuration.ChannelPrefix = RedisChannel.Literal($"{config["Redis:KeyPrefix"] ?? "bizconnect"}:{environment.ToLowerInvariant()}:{application}:signalr:v1");
            options.Configuration.AbortOnConnectFail = false;
            options.Configuration.ConnectTimeout = config.GetValue("Redis:TimeoutMilliseconds", 500);
        });
        return services;
    }
}
