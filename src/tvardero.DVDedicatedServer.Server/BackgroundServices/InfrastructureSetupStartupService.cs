using tvardero.DVDedicatedServer.Server.Util;

namespace tvardero.DVDedicatedServer.Server.BackgroundServices;

public class InfrastructureSetupStartupService : AwaitReadyBackgroundService
{
    private readonly ServerPaths _paths;

    public InfrastructureSetupStartupService(ServerPaths paths)
    {
        _paths = paths;
    }

    /// <inheritdoc />
    protected override Task BeforeReady(CancellationToken stoppingToken)
    {
        try
        {
            CreateDirectories();
            
            
            return Task.CompletedTask;
        }
        catch (Exception exception) { return Task.FromException(exception); }
    }

    private void CreateDirectories()
    {
        // ensure temp path is cleared before server startup
        Directory.Delete(_paths.Temp, true);
        
        foreach (string directory in _paths.All)
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <inheritdoc />
    protected override Task AfterReady(CancellationToken stoppingToken) => Task.CompletedTask;
}
