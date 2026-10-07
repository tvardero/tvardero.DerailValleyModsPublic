namespace tvardero.DVDedicatedServer.Server.Types;

/// <summary>Identifies a network entity.</summary>
/// <param name="Value">Underlying identifier.</param>
/// <typeparam name="TEntity">Entity type.</typeparam>
public record struct NetId<TEntity>(Guid Value);
