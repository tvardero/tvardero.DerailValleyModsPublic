using Signals.Common;
using Signals.Common.Aspects;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>Builds the DV Signals pack in code: the same thing its Unity exporter would put in an asset bundle.</summary>
internal static class PackBuilder
{
    private const float TRACK_OFFSET = -2f; // negative is the right side of the track
    private const int LASER_POINTER_LAYER = 15; // the comms radio looks for signals here

    private static readonly string[] MainStops = ["STOP_RESERVED", "STOP_SPECIAL", "STOP_DETECTED"];

    private static readonly string[] NextStops =
        ["STOP_RESERVED", "STOP_SPECIAL", "STOP_DETECTED", "STOP_AGAINST", "STOP_SHUNTING_DISALLOWED", "RESTRICTING"];

    public static SignalPack Build(UnityModManager.ModInfo info)
    {
        // Prefabs live under an inactive parent, so that nothing on them runs until DV Signals makes a copy.
        var holder = new GameObject("US Signals prefabs");
        holder.SetActive(false);
        Object.DontDestroyOnLoad(holder);

        var single = Mast(holder.transform, 1);
        var twoRoutes = Mast(holder.transform, 2);
        var dwarf = Dwarf(holder.transform);

        var pack = ScriptableObject.CreateInstance<SignalPack>();
        pack.name = info.Id;
        pack.ModId = info.Id;
        pack.ModName = info.DisplayName;
        pack.Author = info.Author;
        pack.Version = info.Version;

        // The signal on the straight leg of a switch has one route. All others may lead over a diverging switch.
        pack.Signal = single;
        pack.DivergingSignal = twoRoutes;
        pack.LeftJunctionSignal = twoRoutes;
        pack.RightJunctionSignal = twoRoutes;
        pack.EntrySignal = twoRoutes;
        pack.ExitSignal = twoRoutes;
        pack.ExitPassengerSignal = twoRoutes;
        pack.ExitMainlineSignal = twoRoutes;
        pack.ShuntingSignal = dwarf;
        return pack;
    }

    private static SignalControllerDefinition Mast(Transform holder, int routes)
    {
        var controller = Controller(holder, $"US mast {routes}");
        var signal = Signal(controller, false, routes);

        var stops = new AspectBaseDefinition[]
        {
            Aspect<TrackReservedAspectDefinition>(signal, "STOP_RESERVED", Indication.Stop),
            Aspect<SpecialRequireReservationAspectDefinition>(signal, "STOP_SPECIAL", Indication.Stop),
            Aspect<SpecialMatchingPathAspectDefinition>(signal, "STOP_SPECIAL", Indication.Stop, a => a.Invert = true),
            Aspect<TrainDetectedAspectDefinition>(signal, "STOP_DETECTED", Indication.Stop,
                a =>
                {
                    a.CrossingCheckMode = CrossingCheckMode.WholeTrack;
                    // Stop for an occupied main line only. Occupied yard and station tracks are left to RESTRICTING.
                    a.IgnoreLogicTracks = true;
                }),
            Aspect<TrainDetectedAspectDefinition>(signal, "RESTRICTING", Indication.Restricting,
                a => a.CrossingCheckMode = CrossingCheckMode.WholeTrack),
        };

        signal.definition.Aspects = [..stops, ..RouteAspects(signal, routes)];
        controller.Signals = [signal.definition];
        return controller;
    }

    private static SignalControllerDefinition Dwarf(Transform holder)
    {
        var controller = Controller(holder, "US dwarf");
        var signal = Signal(controller, true, 2);

        var first = new AspectBaseDefinition[]
        {
            Aspect<TrackReservedAspectDefinition>(signal, "STOP_RESERVED", Indication.Stop),
            Aspect<SpecialRequireReservationAspectDefinition>(signal, "STOP_SPECIAL", Indication.Stop),
            Aspect<MatchingPathAspectDefinition>(signal, "STOP_AGAINST", Indication.Stop, a => a.Invert = true),
            Aspect<ShuntingAllowedAspectDefinition>(signal, "STOP_SHUNTING_DISALLOWED", Indication.Stop, a => a.Invert = true),
            // Yard moves may enter an occupied track, at restricted speed.
            Aspect<TrainDetectedAspectDefinition>(signal, "RESTRICTING", Indication.Restricting,
                a => a.CrossingCheckMode = CrossingCheckMode.WholeTrack),
        };
        foreach (var stop in first.Take(4)) stop.DisallowPassing = true;
        first[4].DisallowPassing = false;

        signal.definition.Aspects = [..first, ..RouteAspects(signal, 2)];
        controller.ShuntingSignals = [signal.definition];
        return controller;
    }

    private static IEnumerable<AspectBaseDefinition> RouteAspects((SignalDefinition definition, SignalVisual visual) signal, int routes)
    {
        var aspects = new List<AspectBaseDefinition>();

        if (routes == 2)
        {
            aspects.Add(Aspect<CombinationAspectDefinition>(signal, "DIVERGING_APPROACH", Indication.DivergingApproach, a =>
                a.Conditions = [Diverging(a.gameObject), NextStop(a.gameObject)]));
        }

        var approach = NextStop(Child(signal.definition.gameObject, "APPROACH"));
        approach.Id = "APPROACH";
        Mark(signal.visual, approach, Indication.Approach);
        aspects.Add(approach);

        if (routes == 2)
        {
            aspects.Add(Aspect<JunctionPathAspectDefinition>(signal, "DIVERGING_CLEAR", Indication.DivergingClear,
                a => a.PathMode = JunctionPathAspectDefinition.JunctionPathMode.AnyDiverging));
        }

        aspects.Add(Aspect<AlwaysActiveAspectDefinition>(signal, "CLEAR", Indication.Clear));
        return aspects;
    }

    private static AspectBaseDefinition Diverging(GameObject parent)
    {
        var diverging = Child(parent, "Diverging").AddComponent<JunctionPathAspectDefinition>();
        diverging.PathMode = JunctionPathAspectDefinition.JunctionPathMode.AnyDiverging;
        return diverging;
    }

    /// <summary>The next mast or dwarf does not let a train pass at speed, or the track ends.</summary>
    private static CombinationAspectDefinition NextStop(GameObject parent)
    {
        var any = Child(parent, "NextStop");

        var main = Child(any, "Main").AddComponent<IsNextAspectAnyAspectDefinition>();
        main.NextIds = NextStops;
        var shunting = Child(any, "Shunting").AddComponent<IsNextAspectAnyAspectDefinition>();
        shunting.NextIds = NextStops;
        shunting.Shunting = true;
        var deadEnd = Child(any, "DeadEnd").AddComponent<IsDeadEndAspectDefinition>();

        var combination = any.AddComponent<CombinationAspectDefinition>();
        combination.Any = true;
        combination.Conditions = [main, shunting, deadEnd];
        return combination;
    }

    private static T Aspect<T>((SignalDefinition definition, SignalVisual visual) signal, string id, Indication indication,
                               Action<T>? configure = null)
        where T : AspectBaseDefinition
    {
        var aspect = Child(signal.definition.gameObject, id).AddComponent<T>();
        aspect.Id = id;
        aspect.DisallowPassing = MainStops.Contains(id);
        configure?.Invoke(aspect);
        Mark(signal.visual, aspect, indication);
        return aspect;
    }

    /// <summary>DV Signals switches the marker on with the aspect, and <see cref="SignalVisual" /> reads it.</summary>
    private static void Mark(SignalVisual visual, AspectBaseDefinition aspect, Indication indication)
    {
        ref var marker = ref visual.Markers[(int)indication];
        if (marker == null)
        {
            marker = Child(visual.gameObject, $"Marker {indication}");
            marker.SetActive(false);
        }

        var changer = aspect.gameObject.AddComponent<ObjectChanger>();
        changer.EnableObjects = [marker];
        aspect.Changer = changer;
    }

    private static SignalControllerDefinition Controller(Transform holder, string name)
    {
        var controller = Child(holder.gameObject, name).AddComponent<SignalControllerDefinition>();
        controller.Offset = TRACK_OFFSET;
        return controller;
    }

    private static (SignalDefinition definition, SignalVisual visual) Signal(SignalControllerDefinition controller, bool dwarf,
                                                                             int routes)
    {
        var signal = Child(controller.gameObject, "Signal");
        signal.layer = LASER_POINTER_LAYER;

        var collider = signal.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        collider.center = new Vector3(0f, dwarf ? 1f : 5f, 0f);
        collider.size = dwarf ? new Vector3(0.8f, 2f, 0.6f) : new Vector3(1.4f, 6f, 0.8f);

        var visual = signal.AddComponent<SignalVisual>();
        visual.Dwarf = dwarf;
        visual.Routes = routes;
        visual.Markers = new GameObject[Enum.GetValues(typeof(Indication)).Length];
        return (signal.AddComponent<SignalDefinition>(), visual);
    }

    private static GameObject Child(GameObject parent, string name)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent.transform, false);
        return child;
    }
}
