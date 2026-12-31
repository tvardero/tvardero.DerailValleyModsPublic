using System.ComponentModel.DataAnnotations;

namespace tvardero.DVDedicatedServer.Server.Options;

public class ServerOptions
{
    public ushort Port { get; set; }

    [Range(-1, int.MaxValue)]
    public int MaxConnections { get; set; }

    [Range(0, int.MaxValue)]
    public int PollingIntervalMilliseconds { get; set; }

    public TimeSpan PollingInterval => TimeSpan.FromMilliseconds(PollingIntervalMilliseconds);
}
