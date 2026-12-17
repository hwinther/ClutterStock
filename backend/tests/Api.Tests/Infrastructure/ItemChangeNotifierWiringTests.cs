using ClutterStock.Domain.Abstractions;
using ClutterStock.Infrastructure.Extensions;
using ClutterStock.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;

namespace ClutterStock.Api.Tests.Infrastructure;

/// <summary>
///     <c>AddInfrastructure</c> decides which <see cref="IItemChangeNotifier" /> the app runs with:
///     Redis when a connection string is configured, the no-op notifier when it is not. Both paths
///     are exercised here without a Redis server — the notifier contract is best-effort, so a
///     multiplexer that never connects must still let every caller through.
/// </summary>
public sealed class ItemChangeNotifierWiringTests
{
    /// <summary>A syntactically valid native connection string; no database is ever opened.</summary>
    private const string Postgres = "Host=localhost;Database=clutterstock;Username=postgres";

    [Fact]
    public void AddInfrastructure_WithoutRedis_RegistersTheNullNotifier()
    {
        using var provider = new ServiceCollection()
            .AddInfrastructure(Postgres)
            .BuildServiceProvider();

        Assert.IsType<NullItemChangeNotifier>(provider.GetRequiredService<IItemChangeNotifier>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddInfrastructure_WithABlankRedisConnectionString_RegistersTheNullNotifier(string redis)
    {
        using var provider = new ServiceCollection()
            .AddInfrastructure(Postgres, redis)
            .BuildServiceProvider();

        Assert.IsType<NullItemChangeNotifier>(provider.GetRequiredService<IItemChangeNotifier>());
    }

    [Theory]
    [InlineData("redis://localhost:6379")]
    [InlineData("localhost:6379")]
    [InlineData("redis://:s3cret@localhost:6379")]
    [InlineData("redis://clutterstock:s3cret@localhost:6379")]
    [InlineData("rediss://localhost:6380")]
    public void AddInfrastructure_WithRedis_RegistersTheRedisNotifier(string redis)
    {
        // Only the registration is asserted here: building the multiplexer is the part that
        // touches the network, and it is covered once below with a short connect timeout.
        var services = new ServiceCollection().AddInfrastructure(Postgres, redis);

        Assert.Contains(services, descriptor =>
                                               descriptor.ServiceType == typeof(IItemChangeNotifier)
                                               && descriptor.ImplementationType == typeof(RedisItemChangeNotifier));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IConnectionMultiplexer));
    }

    [Fact]
    public void AddInfrastructure_WithRedis_ResolvesARedisNotifier()
    {
        // Native configuration form, so the connect timeout can be kept short: nothing is
        // listening on port 1 and AddInfrastructure sets AbortOnConnectFail=false.
        using var provider = new ServiceCollection()
            .AddInfrastructure(Postgres, "localhost:1,connectTimeout=200")
            .AddLogging()
            .BuildServiceProvider();

        Assert.IsType<RedisItemChangeNotifier>(provider.GetRequiredService<IItemChangeNotifier>());
    }

    [Fact]
    public async Task NullItemChangeNotifier_PublishAsync_CompletesWithoutDoingAnything()
    {
        var notifier = new NullItemChangeNotifier();

        var publish = notifier.PublishAsync(new ItemCreated(1, 2), TestContext.Current.CancellationToken);

        // Nothing to wait for: the task is already finished, and finished without a fault.
        Assert.True(publish.IsCompletedSuccessfully);
        await publish;
    }

    [Fact]
    public async Task RedisItemChangeNotifier_WhenRedisIsUnreachable_SwallowsTheFailure()
    {
        // Port 1 on loopback refuses connections, and AbortOnConnectFail=false means the
        // multiplexer is usable (if pointless) straight away — publishing then fails inside
        // RedisItemChangeNotifier, which must log and swallow it so that the item mutation
        // which triggered it still succeeds. Every change kind goes through the same path.
        await using var redis = await ConnectionMultiplexer.ConnectAsync(new ConfigurationOptions
        {
            EndPoints = { "localhost:1" },
            AbortOnConnectFail = false,
            ConnectTimeout = 500,
            SyncTimeout = 500,
            AsyncTimeout = 500
        });

        var notifier = new RedisItemChangeNotifier(redis, NullLogger<RedisItemChangeNotifier>.Instance);
        var token = TestContext.Current.CancellationToken;

        await notifier.PublishAsync(new ItemCreated(1, 2), token);
        await notifier.PublishAsync(new ItemUpdated(1, 2), token);
        await notifier.PublishAsync(new ItemDeleted(1, 2), token);

        Assert.False(redis.IsConnected);
    }
}
