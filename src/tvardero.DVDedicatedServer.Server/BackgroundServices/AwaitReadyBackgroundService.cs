namespace tvardero.DVDedicatedServer.Server.BackgroundServices;

/// <summary>
/// A <see cref="BackgroundService"/> whose startup work has two phases: <see cref="BeforeReady"/>, which
/// <see cref="StartAsync"/> blocks on - so the generic host does not finish starting until it completes, and in
/// particular ASP.NET Core's own hosted service does not start accepting traffic before it does - and
/// <see cref="AfterReady"/>, which then runs in the background for the remaining lifetime of the service, same as
/// a plain <see cref="BackgroundService.ExecuteAsync"/>. Other services can depend on <see cref="AwaitReady"/>
/// instead of blocking the host themselves.
/// </summary>
public abstract class AwaitReadyBackgroundService : BackgroundService
{
    private readonly TaskCompletionSource _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Initializes <see cref="AwaitReady"/> so it's available to callers before the service starts.</summary>
    protected AwaitReadyBackgroundService()
    {
        AwaitReady = _tcs.Task;
    }

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await BeforeReady(cancellationToken);
            _tcs.SetResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _tcs.SetCanceled(cancellationToken);
            throw;
        }
        catch (Exception e)
        {
            _tcs.SetException(e);
            throw;
        }

        await base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected sealed override Task ExecuteAsync(CancellationToken stoppingToken) => AfterReady(stoppingToken);

    /// <summary><c>true</c> once <see cref="BeforeReady"/> has completed successfully.</summary>
    public bool IsReady => AwaitReady.IsCompletedSuccessfully;

    /// <summary>
    /// Completes when <see cref="BeforeReady"/> finishes: successfully, canceled if startup is aborted first, or
    /// faulted if it throws.
    /// </summary>
    public Task AwaitReady { get; }

    /// <summary>Startup work the host blocks on before this service - and the app as a whole - is considered started.</summary>
    protected abstract Task BeforeReady(CancellationToken stoppingToken);

    /// <summary>
    /// Work to run in the background once <see cref="BeforeReady"/> signals ready, for the remaining lifetime of
    /// the service. Unlike <see cref="BeforeReady"/>, does not delay the host from finishing startup.
    /// </summary>
    protected abstract Task AfterReady(CancellationToken stoppingToken);
}
