using LiteNetLib;
using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Networking;

[PublicAPI]
public class ClientConnectionManager
{
    private NetManager? _server;

    public int ConnectionsCount => _server?.ConnectedPeersCount ?? 0;

    internal void HandlePeerConnected(NetPeer peer)
    {
        throw new NotImplementedException();
    }

    internal void HandlePeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo)
    {
        throw new NotImplementedException();
    }

    internal void LinkServer(NetManager server)
    {
        _server = server;
    }

    internal void UnlinkServer()
    {
        _server = null;
    }
}
