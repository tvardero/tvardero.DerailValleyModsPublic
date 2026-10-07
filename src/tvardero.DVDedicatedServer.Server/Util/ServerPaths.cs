namespace tvardero.DVDedicatedServer.Server.Util;

/// <summary> Absolute paths of the dedicated server's runtime directory layout, rooted at the content root. </summary>
public sealed class ServerPaths
{
    /// <param name="root">Directory the runtime layout is rooted at (the content root).</param>
    public ServerPaths(string root)
    {
        Root = root;
        ServerMods = Path.Combine(Root, "server-mods");
        ClientMods = Path.Combine(Root, "client-mods");
        Save = Path.Combine(Root, "save");
        Backups = Path.Combine(Root, "backups");
        Logs = Path.Combine(Root, "logs");
        Temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    }

    public string Root { get; }

    public string ServerMods { get; }

    public string ClientMods { get; }

    public string Save { get; }

    public string Backups { get; }

    public string Logs { get; }

    public string Temp { get; }

    /// <summary>All runtime directories in the layout.</summary>
    public IEnumerable<string> All => [ServerMods, ClientMods, Save, Backups, Logs, Temp];
}
