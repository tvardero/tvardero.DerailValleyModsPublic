using Microsoft.Extensions.Hosting;
using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.HostedServices;

[PublicAPI]
public abstract class AwaitReadyHostedServiceBase : BackgroundService
{
    private readonly TaskCompletionSource _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc />
    protected AwaitReadyHostedServiceBase()
    {
        AwaitReady = _tcs.Task;
    }

    public Task AwaitReady { get; }

    public bool IsReady => AwaitReady.IsCompletedSuccessfully;

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await BeforeReady(cancellationToken);
            _tcs.SetResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { _tcs.SetCanceled(cancellationToken); }
        catch (Exception e) { _tcs.SetException(e); }

        await base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected sealed override Task ExecuteAsync(CancellationToken stoppingToken) => AfterReady(stoppingToken);

    protected abstract Task BeforeReady(CancellationToken cancellationToken);

    protected abstract Task AfterReady(CancellationToken stoppingToken);
}
