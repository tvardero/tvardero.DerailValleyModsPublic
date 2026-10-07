using ZiggyCreatures.Caching.Fusion;

namespace tvardero.DVDedicatedServer.Server.Extensions;

public static partial class ApplicationBuilderExtensions
{
    public static WebApplicationBuilder ConfigureServerCaching(this WebApplicationBuilder builder)
    {
        builder.Services.AddFusionCache()
            .WithDefaultEntryOptions(new FusionCacheEntryOptions
            {
                Duration = TimeSpan.FromMinutes(1),
                JitterMaxDuration = TimeSpan.FromSeconds(10),

                IsFailSafeEnabled = true,
                FailSafeMaxDuration = TimeSpan.FromHours(1),
                FailSafeThrottleDuration = TimeSpan.FromSeconds(30),

                FactorySoftTimeout = TimeSpan.FromSeconds(5),
                FactoryHardTimeout = TimeSpan.FromSeconds(5),
                AllowTimedOutFactoryBackgroundCompletion = false,
            })
            // no L2/distributed cache is registered, but FusionCache still needs a serializer for fail-safe's
            // stale-entry snapshots
            .WithSystemTextJsonSerializer();

        return builder;
    }
}
