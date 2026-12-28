using BlogAPI.Domain.Interfaces;
using BlogAPI.Infrastructure;
using BlogAPI.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BlogAPI.UnitTests.Infrastructure;

public class DependencyInjectionTests
{
    // A JSON file delivers the boolean as "True"; an environment variable delivers what was typed, such as "true"
    [Theory]
    [InlineData("True", typeof(RedisCacheService))]
    [InlineData("true", typeof(RedisCacheService))]
    [InlineData("False", typeof(NullCacheService))]
    [InlineData(null, typeof(NullCacheService))]
    public void AddInfrastructure_RegistersCacheAccordingToSettings(string? enabled, Type expectedCache)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RedisSettings:Enabled"] = enabled,
                ["RedisSettings:ConnectionString"] = "localhost:1", // nothing listens here: the test needs no Redis
                ["RedisSettings:ConnectTimeout"] = "100",
                ["RedisSettings:ConnectRetry"] = "1"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddInfrastructure(configuration);

        services.Single(s => s.ServiceType == typeof(ICacheService)).ImplementationType.Should().Be(expectedCache);
    }
}
