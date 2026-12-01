
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace MyFunctionApp.Extensions;

public static class RedisServiceExtensions
{
    public static IServiceCollection AddAzureManagedRedis(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var endpoint = configuration["Redis:Endpoint"];
            var password = configuration["Redis:Password"];

            if (string.IsNullOrWhiteSpace(endpoint) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "Redis configuration is missing.");
            }

            var options = new ConfigurationOptions
            {
                EndPoints = { endpoint },
                Password = password,
                Ssl = true,
                AbortOnConnectFail = false,
                ConnectTimeout = 10000,
                SyncTimeout = 10000,
                Protocol = RedisProtocol.Resp3
            };

            return ConnectionMultiplexer.Connect(options);
        });

        return services;
    }
}
