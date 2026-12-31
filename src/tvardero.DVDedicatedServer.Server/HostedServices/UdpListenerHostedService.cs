using LiteNetLib;
using Microsoft.Extensions.Options;
using tvardero.DVDedicatedServer.Server.Networking;
using tvardero.DVDedicatedServer.Server.Options;

namespace tvardero.DVDedicatedServer.Server.HostedServices;

public class UdpListenerHostedService : AwaitReadyHostedServiceBase
{
    private readonly InfraInitHostedService _infraInitHostedService;
    private readonly IOptionsMonitor<ServerOptions> _serverOptions;
    private readonly ClientConnectionManager _clientConnectionManager;
    private NetManager? _server;
    private EventBasedNetListener? _listener;

    public UdpListenerHostedService(
        InfraInitHostedService infraInitHostedService,
        IOptionsMonitor<ServerOptions> serverOptions,
        ClientConnectionManager clientConnectionManager)
    {
        _infraInitHostedService = infraInitHostedService;
        _serverOptions = serverOptions;
        _clientConnectionManager = clientConnectionManager;
    }

    /// <inheritdoc />
    protected override async Task BeforeReady(CancellationToken cancellationToken)
    {
        await _infraInitHostedService.AwaitReady;

        _listener = new EventBasedNetListener();
        _server = new NetManager(_listener);

        _clientConnectionManager.LinkServer(_server);

        _listener.ConnectionRequestEvent += request =>
        {
            int maxConnections = _serverOptions.CurrentValue.MaxConnections;

            if (maxConnections == -1 || _server.ConnectedPeersCount < maxConnections) { request.Accept(); }
            else { request.Reject(); }
        };

        _listener.PeerConnectedEvent += peer => { _clientConnectionManager.HandlePeerConnected(peer); };
        _listener.PeerDisconnectedEvent += (peer, info) => { _clientConnectionManager.HandlePeerDisconnected(peer, info); };

        _server.Start(_serverOptions.CurrentValue.Port);
    }

    /// <inheritdoc />
    protected override async Task AfterReady(CancellationToken stoppingToken)
    {
        var timer = new PeriodicTimer(_serverOptions.CurrentValue.PollingInterval);
        using IDisposable? onSettingsChange = _serverOptions.OnChange(newOptions => timer.Period = newOptions.PollingInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            _server!.PollEvents();

            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }

        _clientConnectionManager.UnlinkServer();
        _server!.Stop();
    }
}
