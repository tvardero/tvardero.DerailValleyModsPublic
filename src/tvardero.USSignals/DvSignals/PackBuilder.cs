using Signals.Common;
using Signals.Common.Aspects;
using tvardero.USSignals.Patches;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>Builds the DV Signals pack in code: the same thing its Unity exporter would put in an asset bundle.</summary>
internal static class PackBuilder
{
    /// <summary>From the middle of the track to a signal, in metres.</summary>
    public const float TrackDistance = 2f;

    private const float TRACK_OFFSET = -TrackDistance; // negative is the right side of the track
    private const int LASER_POINTER_LAYER = 15; // the comms radio looks for signals here

    private static readonly string[] Stops = [SpurStopPatch.ID, CrossingStopPatch.ID, "STOP_RESERVED", "STOP_SPECIAL", "STOP_DETECTED"];
    private static readonly string[] NextStops = [..Stops, "RESTRICTING", AbsBlocks.STOP];
    private static readonly string[] NextDiverging =
        ["DIVERGING_CLEAR", "DIVERGING_APPROACH", "DIVERGING_APPROACH_DIVERGING", "DIVERGING_APPROACH_RESTRICTING"];

    // The signals that never show restricting. A pack has no place for them.
    private static (SignalControllerDefinition Single, SignalControllerDefinition TwoRoutes, SignalControllerDefinition Dwarf) _stopping;

    private static SignalControllerDefinition _distant = null!;

    private static SignalControllerDefinition _intermediate = null!;

    /// <summary>The intermediate block signal, which a pack has no field for.</summary>
    public static SignalControllerDefinition Intermediate => _intermediate;

    /// <summary>The distant signal. A pack's own field for it would have DV Signals place distants by its rules.</summary>
    public static SignalControllerDefinition Distant => _distant;

    /// <summary>The signal of <paramref name="pack" /> for a place, with or without restricting.</summary>
    public static SignalControllerDefinition Definition(SignalPack pack, bool dwarf, int routes, bool restricting)
    {
        if (restricting) return dwarf ? pack.ShuntingSignal! : routes == 2 ? pack.DivergingSignal! : pack.Signal;
        return dwarf ? _stopping.Dwarf : routes == 2 ? _stopping.TwoRoutes : _stopping.Single;
    }

    public static SignalPack Build(UnityModManager.ModInfo info)
    {
        // Prefabs live under an inactive parent, so that nothing on them runs until DV Signals makes a copy.
        var holder = new GameObject("US Signals prefabs");
        holder.SetActive(false);
        Object.DontDestroyOnLoad(holder);

        var single = Controller(holder.transform, false, 1, true);
        var twoRoutes = Controller(holder.transform, false, 2, true);
        var dwarf = Controller(holder.transform, true, 2, true);
        _stopping = (Controller(holder.transform, false, 1, false), Controller(holder.transform, false, 2, false),
            Controller(holder.transform, true, 2, false));
        _distant = DistantController(holder.transform);
        _intermediate = IntermediateController(holder.transform);

        var pack = ScriptableObject.CreateInstance<SignalPack>();
        pack.name = info.Id;
        pack.ModId = info.Id;
        pack.ModName = info.DisplayName;
        pack.Author = info.Author;
        pack.Version = info.Version;

        // UsSignalPlacer picks Signal, DivergingSignal or ShuntingSignal itself. The others fill in what a pack should have.
        pack.Signal = single;
        pack.DivergingSignal = twoRoutes;
        pack.LeftJunctionSignal = twoRoutes;
        pack.RightJunctionSignal = twoRoutes;
        pack.EntrySignal = twoRoutes;
        pack.ExitSignal = twoRoutes;
        pack.ExitPassengerSignal = twoRoutes;
        pack.ExitMainlineSignal = twoRoutes;
        // Dwarfs. UsSignalPlacer makes them main line signals, like masts.
        pack.ShuntingSignal = dwarf;
        return pack;
    }

    /// <summary>
    /// Masts and dwarfs are the same signal in a bigger or smaller body, with one set of rules for trains and yard moves alike.
    /// </summary>
    private static SignalControllerDefinition Controller(Transform holder, bool dwarf, int routes,
                                                          bool restricting)
    {
        var controller = Child(holder.gameObject, (dwarf ? "US dwarf" : $"US mast {routes}") + (restricting ? "" : " without restricting")).AddComponent<SignalControllerDefinition>();
        controller.Offset = TRACK_OFFSET;
        var signal = Signal(controller, dwarf, routes);

        var rules = new List<AspectBaseDefinition>
        {
            Aspect<TrackReservedAspectDefinition>(signal, "STOP_RESERVED", Indication.Stop),
            Aspect<SpecialRequireReservationAspectDefinition>(signal, "STOP_SPECIAL", Indication.Stop),
        };

        // Never met until CrossingStopPatch answers for it.
        rules.Insert(0, Aspect<CombinationAspectDefinition>(signal, CrossingStopPatch.ID, Indication.Stop, a =>
        {
            a.Any = true;
            a.Conditions = [];
        }));

        // Never met until SpurStopPatch answers for it.
        rules.Insert(0, Aspect<CombinationAspectDefinition>(signal, SpurStopPatch.ID, Indication.Stop, a =>
        {
            a.Any = true;
            a.Conditions = [];
        }));

        if (restricting)
        {
            // An occupied block is a stop until the player reserves the route through this signal.
            rules.Add(Aspect<CombinationAspectDefinition>(signal, "STOP_DETECTED", Indication.Stop, a =>
                a.Conditions = [Occupied(Child(a.gameObject, "Occupied")), NotReserved(a.gameObject)]));
            // A switch set against the route needs no reservation.
            rules.Add(Aspect<CombinationAspectDefinition>(signal, "RESTRICTING", Indication.Restricting, a =>
            {
                a.Any = true;
                a.Conditions = [Occupied(Child(a.gameObject, "Occupied")), Misaligned(Child(a.gameObject, "Misaligned"))];
            }));
        }
        else
        {
            rules.Add(Aspect<SpecialMatchingPathAspectDefinition>(signal, "STOP_SPECIAL", Indication.Stop, a => a.Invert = true));
            rules.Add(Aspect<TrainDetectedAspectDefinition>(signal, "STOP_DETECTED", Indication.Stop,
                a => a.CrossingCheckMode = CrossingCheckMode.WholeTrack));
        }

        signal.definition.Aspects = [..rules, ..RouteAspects(signal, routes)];
        controller.Signals = [signal.definition];
        return controller;
    }

    /// <summary>Shows what <see cref="AbsBlocks" /> says. <see cref="AbsPatch" /> answers for all but clear.</summary>
    private static SignalControllerDefinition IntermediateController(Transform holder)
    {
        var controller = Child(holder.gameObject, "US intermediate").AddComponent<SignalControllerDefinition>();
        controller.Offset = TRACK_OFFSET;
        var signal = Signal(controller, false, 1);

        signal.definition.Aspects =
        [
            // Not among the stops that forbid passing: a train may pass it at restricted speed after stopping.
            Never(signal, AbsBlocks.STOP, Indication.StopAndProceed),
            Never(signal, AbsBlocks.DIVERGING, Indication.ApproachDiverging),
            Never(signal, AbsBlocks.RESTRICTING, Indication.ApproachRestricting),
            Never(signal, AbsBlocks.APPROACH, Indication.Approach),
            Never(signal, AbsBlocks.ADVANCE, Indication.AdvanceApproach),
            Never(signal, AbsBlocks.ADVANCE_DIVERGING, Indication.AdvanceApproachDiverging),
            Never(signal, AbsBlocks.ADVANCE_RESTRICTING, Indication.AdvanceApproachRestricting),
            Aspect<AlwaysActiveAspectDefinition>(signal, "CLEAR", Indication.Clear),
        ];
        controller.Signals = [signal.definition];
        return controller;
    }

    /// <summary>A combination of nothing, which is never met without a patch.</summary>
    private static AspectBaseDefinition Never((SignalDefinition definition, SignalVisual visual) signal, string id,
                                              Indication indication) =>
        Aspect<CombinationAspectDefinition>(signal, id, indication, a =>
        {
            a.Any = true;
            a.Conditions = [];
        });

    /// <summary>Follows the signal it announces, which DV Signals gives it as its next one.</summary>
    private static SignalControllerDefinition DistantController(Transform holder)
    {
        var controller = Child(holder.gameObject, "US distant").AddComponent<SignalControllerDefinition>();
        controller.Offset = TRACK_OFFSET;
        var signal = Signal(controller, false, 1);
        signal.visual.Distant = true;

        signal.definition.Aspects =
        [
            Next(signal, "DISTANT_RESTRICTING", Indication.ApproachRestricting, "RESTRICTING"),
            Next(signal, "DISTANT_DIVERGING", Indication.ApproachDiverging, NextDiverging),
            Next(signal, "DISTANT_CLEAR", Indication.ApproachClear, "CLEAR", "APPROACH", "APPROACH_DIVERGING",
                "ADVANCE_APPROACH_DIVERGING", "APPROACH_RESTRICTING", "ADVANCE_APPROACH_RESTRICTING", AbsBlocks.ADVANCE),
            // Stop, and anything unknown.
            Aspect<AlwaysActiveAspectDefinition>(signal, "DISTANT_APPROACH", Indication.Approach),
        ];
        controller.Signals = [signal.definition];
        return controller;

        static AspectBaseDefinition Next((SignalDefinition definition, SignalVisual visual) signal, string id, Indication indication,
                                         params string[] ids) =>
            Aspect<IsNextAspectAnyAspectDefinition>(signal, id, indication, a => a.NextIds = ids);
    }

    private static IEnumerable<AspectBaseDefinition> RouteAspects((SignalDefinition definition, SignalVisual visual) signal, int routes)
    {
        var aspects = new List<AspectBaseDefinition>();

        if (routes == 2)
        {
            aspects.Add(Aspect<CombinationAspectDefinition>(signal, "DIVERGING_APPROACH_RESTRICTING",
                Indication.DivergingApproachRestricting,
                a => a.Conditions = [Diverging(a.gameObject), NextShows(a.gameObject, "RESTRICTING")]));
            aspects.Add(Aspect<CombinationAspectDefinition>(signal, "DIVERGING_APPROACH", Indication.DivergingApproach, a =>
                a.Conditions = [Diverging(a.gameObject), NextStop(a.gameObject)]));
            aspects.Add(Aspect<CombinationAspectDefinition>(signal, "DIVERGING_APPROACH_DIVERGING",
                Indication.DivergingApproachDiverging,
                a => a.Conditions = [Diverging(a.gameObject), NextSetDiverging(a.gameObject)]));
        }

        // After the diverging aspects of this signal only: a diverging route here with a clear one next stays diverging clear.
        var restrictingNext = NextShows(Child(signal.definition.gameObject, "APPROACH_RESTRICTING"), "RESTRICTING");
        restrictingNext.Id = "APPROACH_RESTRICTING";
        Mark(signal.visual, restrictingNext, Indication.ApproachRestricting);
        aspects.Add(restrictingNext);
        var approach = NextStop(Child(signal.definition.gameObject, "APPROACH"));
        approach.Id = "APPROACH";
        Mark(signal.visual, approach, Indication.Approach);
        aspects.Add(approach);

        if (routes == 2)
        {
            aspects.Add(Aspect<JunctionPathAspectDefinition>(signal, "DIVERGING_CLEAR", Indication.DivergingClear,
                a => a.PathMode = JunctionPathAspectDefinition.JunctionPathMode.AnyDiverging));
        }

        // After the diverging aspects, so that a diverging route here is not taken for a straight one.
        var approachDiverging = NextSetDiverging(Child(signal.definition.gameObject, "APPROACH_DIVERGING"));
        approachDiverging.Id = "APPROACH_DIVERGING";
        Mark(signal.visual, approachDiverging, Indication.ApproachDiverging);
        aspects.Add(approachDiverging);

        var advanceRestricting = Child(signal.definition.gameObject, "ADVANCE_APPROACH_RESTRICTING")
            .AddComponent<IsNextAspectAnyAspectDefinition>();
        advanceRestricting.NextIds = ["APPROACH_RESTRICTING"];
        advanceRestricting.Id = "ADVANCE_APPROACH_RESTRICTING";
        Mark(signal.visual, advanceRestricting, Indication.AdvanceApproachRestricting);
        aspects.Add(advanceRestricting);

        var advanceDiverging = Child(signal.definition.gameObject, "ADVANCE_APPROACH_DIVERGING")
            .AddComponent<IsNextAspectAnyAspectDefinition>();
        advanceDiverging.NextIds = ["APPROACH_DIVERGING", AbsBlocks.DIVERGING];
        advanceDiverging.Id = "ADVANCE_APPROACH_DIVERGING";
        Mark(signal.visual, advanceDiverging, Indication.AdvanceApproachDiverging);
        aspects.Add(advanceDiverging);

        // In front of four state blocks. Never met until AbsPatch answers for it.
        aspects.Add(Never(signal, AbsBlocks.ADVANCE, Indication.AdvanceApproach));

        aspects.Add(Aspect<AlwaysActiveAspectDefinition>(signal, "CLEAR", Indication.Clear));
        return aspects;
    }

    private static AspectBaseDefinition Occupied(GameObject parent)
    {
        var occupied = parent.AddComponent<TrainDetectedAspectDefinition>();
        occupied.CrossingCheckMode = CrossingCheckMode.WholeTrack;
        return occupied;
    }

    /// <summary>A switch on the way is set against the route.</summary>
    private static AspectBaseDefinition Misaligned(GameObject parent)
    {
        var misaligned = parent.AddComponent<SpecialMatchingPathAspectDefinition>();
        misaligned.Invert = true;
        return misaligned;
    }

    private static AspectBaseDefinition NotReserved(GameObject parent)
    {
        var reserved = Child(parent, "NotReserved").AddComponent<TrackReservedAspectDefinition>();
        reserved.BySelf = true;
        reserved.Invert = true;
        return reserved;
    }

    private static AspectBaseDefinition Diverging(GameObject parent)
    {
        var diverging = Child(parent, "Diverging").AddComponent<JunctionPathAspectDefinition>();
        diverging.PathMode = JunctionPathAspectDefinition.JunctionPathMode.AnyDiverging;
        return diverging;
    }

    private static AspectBaseDefinition NextShows(GameObject parent, string id)
    {
        var next = Child(parent, "Next " + id).AddComponent<IsNextAspectAnyAspectDefinition>();
        next.NextIds = [id];
        return next;
    }

    /// <summary>The next signal shows a diverging route.</summary>
    private static AspectBaseDefinition NextSetDiverging(GameObject parent)
    {
        var next = Child(parent, "NextDiverging").AddComponent<IsNextAspectAnyAspectDefinition>();
        next.NextIds = NextDiverging;
        return next;
    }

    /// <summary>The next mast or dwarf does not let a train pass at speed, or the track ends.</summary>
    private static CombinationAspectDefinition NextStop(GameObject parent)
    {
        var any = Child(parent, "NextStop");

        var next = Child(any, "Next").AddComponent<IsNextAspectAnyAspectDefinition>();
        next.NextIds = NextStops;
        var deadEnd = Child(any, "DeadEnd").AddComponent<IsDeadEndAspectDefinition>();

        var combination = any.AddComponent<CombinationAspectDefinition>();
        combination.Any = true;
        combination.Conditions = [next, deadEnd];
        return combination;
    }

    private static T Aspect<T>((SignalDefinition definition, SignalVisual visual) signal, string id, Indication indication,
                               Action<T>? configure = null)
        where T : AspectBaseDefinition
    {
        var aspect = Child(signal.definition.gameObject, id).AddComponent<T>();
        aspect.Id = id;
        aspect.DisallowPassing = Stops.Contains(id);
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
        var definition = signal.AddComponent<SignalDefinition>();
        // Shows the image when the player points at the signal. DV Signals only adds it to packs it loads from bundles.
        signal.AddComponent(Reflect.Find("Signals.Game.SignalHover"));
        return (definition, visual);
    }

    private static GameObject Child(GameObject parent, string name)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent.transform, false);
        return child;
    }
}
