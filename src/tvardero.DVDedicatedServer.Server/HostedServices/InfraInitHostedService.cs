using tvardero.DVDedicatedServer.Server.Util;

namespace tvardero.DVDedicatedServer.Server.HostedServices;

public sealed class InfraInitHostedService : AwaitReadyHostedServiceBase
{
    private readonly ServerPaths _paths;

    public InfraInitHostedService(ServerPaths paths)
    {
        _paths = paths;
    }

    /// <inheritdoc />
    protected override Task BeforeReady(CancellationToken cancellationToken)
    {
        PrepareFolderLayout();

        return Task.CompletedTask;
    }

    private void PrepareFolderLayout()
    {
        foreach (string path in _paths.All) { Directory.CreateDirectory(path); }
    }

    /// <inheritdoc />
    protected override Task AfterReady(CancellationToken stoppingToken)
    {
        return Task.CompletedTask;
    }
}
