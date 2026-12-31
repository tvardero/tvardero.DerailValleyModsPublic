using System.Reflection;

namespace tvardero.USSignals.DvSignals;

/// <summary>The routes the player has reserved in DV Signals.</summary>
internal static class Reservations
{
    private static MethodInfo? _has;

    public static bool Has(object signal)
    {
        _has ??= Reflect.Find("Signals.Game.Railway.TrackReserver")
                        .GetMethod("HasReservation", Reflect.STATIC, null, [signal.GetType()], null)!;
        return (bool)_has.Invoke(null, [signal]);
    }
}
