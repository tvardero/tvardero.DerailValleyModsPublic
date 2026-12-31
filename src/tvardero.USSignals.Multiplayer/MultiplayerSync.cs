using MPAPI;
using MPAPI.Interfaces.Packets;
using tvardero.JetBrains.Annotations;

namespace tvardero.USSignals.Multiplayer;

/// <summary>
/// Makes clients use the host's signal settings. DV Signals syncs the signals' state itself. The host sends the settings as a
/// player connects, before the save game, so the client has them when it places its signals.
/// </summary>
[PublicAPI]
public static class MultiplayerSync
{
    public static void Start(Settings settings)
    {
        MultiplayerAPI.ServerStarted += server =>
            server.OnPlayerConnected += player => server.SendPacketToPlayer(SettingsPacket.Of(settings.ForClients), player);

        MultiplayerAPI.ClientStarted += client => client.RegisterPacket<SettingsPacket>(packet =>
        {
            // The host is a client too.
            if (MultiplayerAPI.Server == null) settings.FollowHost(packet.Read());
        });
        MultiplayerAPI.ClientStopped += () => settings.FollowHost(null);

        settings.Saved += () => MultiplayerAPI.Server?.SendPacketToAll(SettingsPacket.Of(settings.ForClients), excludeSelf: true);
    }
}

/// <summary>Public properties are what Multiplayer sends.</summary>
[PublicAPI]
public sealed class SettingsPacket : IPacket
{
    public int MastStyle { get; set; }
    public int DwarfStyle { get; set; }
    public int Restricting { get; set; }
    public int TrainLength { get; set; }
    public string Rulebook { get; set; } = "";

    internal static SettingsPacket Of(SharedSettings settings) => new()
    {
        MastStyle = (int)settings.MastStyle,
        DwarfStyle = (int)settings.DwarfStyle,
        Restricting = (int)settings.Restricting,
        TrainLength = settings.TrainLength,
        Rulebook = settings.Rulebook,
    };

    internal SharedSettings Read() =>
        new((HeadStyle)MastStyle, (HeadStyle)DwarfStyle, (RestrictingAspect)Restricting, TrainLength, Rulebook);
}
