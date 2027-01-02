using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using Signals.Common;
using tvardero.JetBrains.Annotations;
using tvardero.USSignals.Hud;
using tvardero.USSignals.Placement;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// Our SignalPlacer for DV Signals. Its base class lives in an assembly that needs game files to compile against, so the subclass
/// is emitted at run time and calls back into the static methods here. Worlds that use another pack go to the previous placer, and
/// so does ours if our placement fails: DV Signals freezes the game while loading a world that has no signals at all.
/// </summary>
[PublicAPI]
public static class UsSignalPlacer
{
    private static SignalPack _pack = null!;
    private static Settings _settings = null!;
    private static object _previous = null!;
    private static UnityModManager.ModEntry.ModLogger _logger = null!;
    private static object? _placer;
    private static bool _ownPlacement;

    /// <summary>What the distant signals of the last placement are made from, until DV Signals asks for them.</summary>
    private static (Builder Builder, WorldTracks World, SignalPlan Plan, RouteReach[] Reach, string[] Names,
        SignalPlacementVariables Variables)? _distants;

    private static PropertyInfo? _current;

    internal static void Install(SignalPack pack, Settings settings, UnityModManager.ModEntry.ModLogger logger)
    {
        _pack = pack;
        _settings = settings;
        _logger = logger;

        // Still in place, under another mod's placer, which would make ours its own previous one.
        if (_current != null) return;

        var property = Reflect.Find("Signals.Game.SignalManager").GetProperty("Placer", Reflect.STATIC)!;
        _placer ??= Activator.CreateInstance(Emit(property.PropertyType));
        _previous = property.GetValue(null);
        property.SetValue(null, _placer);
        _current = property;
    }

    internal static void Uninstall()
    {
        if (_current == null || !ReferenceEquals(_current.GetValue(null), _placer)) return;
        _current.SetValue(null, _previous);
        _current = null;
    }

    /// <summary>Called by the emitted class in place of <c>CreateSignals</c>.</summary>
    public static void CreateSignals(object pack, object registry)
    {
        _ownPlacement = ReferenceEquals(pack, _pack) && TryPlace((IDictionary)registry);
        if (!_ownPlacement) Forward(nameof(CreateSignals), pack, registry);
    }

    /// <summary>Called by the emitted class in place of <c>MergeSignals</c>. The signals we place are never merged.</summary>
    public static int MergeSignals(object pack, object registry) =>
        _ownPlacement ? 0 : (int)Forward(nameof(MergeSignals), pack, registry)!;

    /// <summary>Called by the emitted class in place of <c>CreateDistantSignals</c>, after the other signals.</summary>
    public static void CreateDistantSignals(object pack, object registry, object distants)
    {
        if (!_ownPlacement)
        {
            Forward(nameof(CreateDistantSignals), pack, registry, distants);
            return;
        }

        if (_distants is not var (builder, world, plan, reach, names, variables)) return;
        _distants = null;

        try
        {
            var blocks = BlockPlanner.Plan(plan);
            foreach (var distant in blocks.Distants)
                builder.AddDistant((IList)distants, distant, reach[distant.Home], names[distant.Home]);
            _logger.Log($"Placed {blocks.Distants.Count} distant signals.");

            if (LoadedRailway.Current is not { } railway) return;
            var diverging = blocks.Lines.Select(l => (reach[l.Home] & (RouteReach.Diverging | RouteReach.DivergingToSignal)) != 0)
                                  .ToArray();
            var ahead = blocks.Lines.Select(l => (reach[l.Home] & RouteReach.StraightToDiverging) != 0).ToArray();
            var restricting = blocks.Lines.Select(l => (reach[l.Home] & RouteReach.Restricting) != 0).ToArray();
            var restrictingAhead = blocks.Lines.Select(l => (reach[l.Home] & RouteReach.StraightToRestricting) != 0).ToArray();
            var added = builder.AddIntermediates(blocks.Lines, diverging, ahead, restricting, restrictingAhead, variables.AbsStates);
            railway.Blocks = new AbsBlocks(world, builder.Controllers, blocks.Lines, added, variables.AbsStates);
            _logger.Log($"Placed {blocks.Lines.Sum(l => l.Signals.Count)} intermediate signals on {blocks.Lines.Count} stretches.");
        }
        catch (Exception e)
        {
            _logger.LogException("Distant signal placement", e);
        }
    }

    private static object? Forward(string method, params object[] arguments) =>
        _previous.GetType().GetMethod(method)!.Invoke(_previous, arguments);

    /// <summary>Writes the placement of the last loaded world to a file and says how that went.</summary>
    internal static string Dump(string folder)
    {
        if (LoadedRailway.Current is not { } railway) return "Nothing to dump: load a save in which US signals were placed.";

        try
        {
            var path = Path.Combine(folder, "SignalDump.json");
            File.WriteAllText(path, PlacementDump.ToJson(railway.Plan, i => GameName(railway.Controllers[i])));
            return $"Written to {path}";
        }
        catch (Exception e)
        {
            _logger.LogException("Signal dump", e);
            return "Could not write the dump, see the Unity Mod Manager log.";
        }
    }

    private static string? GameName(object controller)
    {
        try
        {
            return controller.Get("Name") as string;
        }
        catch (Exception)
        {
            return null; // the world it was in is gone
        }
    }

    /// <returns>Whether any signals were placed. If not, nothing of ours is left behind.</returns>
    private static bool TryPlace(IDictionary registry)
    {
        Builder? builder = null;
        LoadedRailway.Current = null;
        _distants = null;
        _settings.PlacedPlatforms = "";
        _settings.PlacedVariables = "";
        try
        {
            var world = WorldTracks.Read();
            // Clients place with the host's numbers, whether or not they have its rulebook file.
            var variables = SignalPlacementText.Read(_settings.Shared.Placed) 
                            ?? SignalPlacementFile.Read() with { Intermediates = Rulebooks.Get(_settings.Shared.Rulebook).HasAbs };
            // Clients place the same signals as the host, whichever of them has Passenger Jobs.
            var platforms = _settings.FollowingHost ? _settings.Shared.Platforms : PassengerJobs.Platforms(_logger);
            var plan = SignalPlanner.Plan(StationMap.Build(world.Layout, variables, platforms));
            builder = new Builder(world, _pack);
            LoadedRailway.Current = new LoadedRailway(world, plan, builder.Controllers);

            // The plan is sorted by switch, so the controllers come out in its order.
            var reach = SignalReach.Of(plan);
            var names = SignalNames.Of(plan);
            foreach (var junction in plan.Signals.Select((signal, i) => (signal, reach[i], names[i])).GroupBy(s => s.signal.Switch))
                builder.AddGroup(registry, junction.Key, junction);

            _logger.Log($"Placed {plan.Signals.Count(s => !s.Dwarf)} mast and {plan.Signals.Count(s => s.Dwarf)} dwarf signals at "
                        + $"{world.Junctions.Count} junctions. {plan.NoRoom} of them have no room where they stand.");

            if (plan.Signals.Count > 0)
            {
                _settings.PlacedVariables = SignalPlacementText.Write(variables);
                _distants = (builder, world, plan, reach, names, variables);
                _settings.PlacedPlatforms = platforms;
                PlaceSigns(world, plan);
                return true;
            }
        }
        catch (Exception e)
        {
            _logger.LogException("Signal placement", e);
        }

        _logger.Error("US signal placement failed, using DV Signals' own placement instead.");
        LoadedRailway.Current = null;
        builder?.Remove();
        registry.Clear();
        return false;
    }

    /// <summary>The signals stand without the signs, so a failure here is only logged.</summary>
    private static void PlaceSigns(WorldTracks world, SignalPlan plan)
    {
        try
        {
            var signs = SignPlanner.Plan(plan);
            SignView.Clear();
            var stops = BufferStops.Read();
            var atStops = 0;
            foreach (var sign in signs.Signs)
            {
                var built = SignView.Build(sign, ((Component)world.Tracks[sign.Track]).transform, SignalVisual.Models);
                if (sign.FromEnd != null && built.AddComponent<TrackEndSign>().Setup(sign.FromEnd, sign.Where, stops, _logger)) atStops++;
            }

            _logger.Log($"The game has {stops.Count} buffer stops, {atStops} of them behind a track end sign.");

            _logger.Log($"Placed {signs.Signs.Count(s => s.Kind == SignKind.YardLimit)} yard limit and "
                        + $"{signs.Signs.Count(s => s.Kind == SignKind.TrackEnd)} track end signs. No room for {signs.NoRoom}.");
        }
        catch (Exception e)
        {
            _logger.LogException("Sign placement", e);
        }
    }

    private static Type Emit(Type placer)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("tvardero.USSignals.Placer"), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("Placer").DefineType("UsSignalPlacerImpl", TypeAttributes.Public, placer);

        foreach (var name in new[] { nameof(CreateSignals), nameof(MergeSignals), nameof(CreateDistantSignals) })
        {
            var overridden = placer.GetMethod(name)!;
            var method = type.DefineMethod(name, MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                overridden.ReturnType, overridden.GetParameters().Select(p => p.ParameterType).ToArray());

            var il = method.GetILGenerator();
            for (var i = 1; i <= overridden.GetParameters().Length; i++) il.Emit(OpCodes.Ldarg, (short)i);
            il.Emit(OpCodes.Call, typeof(UsSignalPlacer).GetMethod(name)!);
            il.Emit(OpCodes.Ret);
            type.DefineMethodOverride(method, overridden);
        }

        return type.CreateType();
    }

    /// <summary>Turns planned signals into DV Signals' controllers and junction groups.</summary>
    private sealed class Builder
    {
        private readonly WorldTracks _world;
        private readonly SignalPack _pack;
        private readonly Type _placer = Reflect.Find("Signals.Game.Generation.SignalPlacer");
        private readonly Type _placement = Reflect.Find("Signals.Game.SignalPlacementInfo");
        private readonly Type _direction = Reflect.Find("Signals.Game.TrackDirection");
        private readonly Type _junctionController = Reflect.Find("Signals.Game.Controllers.JunctionSignalController");
        private readonly Type _trackController = Reflect.Find("Signals.Game.Controllers.TrackSignalController");
        private readonly Type _group = Reflect.Find("Signals.Game.JunctionSignalGroup");
        private readonly Type _distantController = Reflect.Find("Signals.Game.Controllers.DistantSignalController");
        private readonly MethodInfo _instantiate;
        public readonly List<object> Controllers = [];

        public Builder(WorldTracks world, SignalPack pack)
        {
            _world = world;
            _pack = pack;
            _instantiate = _placer.GetMethod("InstantiateFromDef", Reflect.STATIC)!;
        }

        public void AddGroup(IDictionary registry, int switchIndex, IEnumerable<(PlannedSignal, RouteReach, string)> signals)
        {
            var junction = switchIndex < 0 ? null : _world.Junctions[switchIndex];
            var facingSignals = new List<object>();
            var advance = new List<object>();
            var trailing = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(_trackController));

            foreach (var (signal, reach, name) in signals)
            {
                var (instance, placement) = Instantiate(signal, reach.HasFlag(RouteReach.Restricting));
                var visual = ((Component)instance).GetComponentInChildren<SignalVisual>(true);
                visual.Limit(reach);
                if (signal.Crossed.Length > 0)
                    ((Component)instance).gameObject.AddComponent<CrossingGuard>().Tracks = signal.Crossed.Select(t => _world.Tracks[t]).ToArray();
                visual.gameObject.AddComponent<HudLabel>().Text = name;

                if (switchIndex < 0)
                {
                    // Nothing but the end of the track ahead: the block is the signal's own track.
                    Create(_trackController, instance, _world.Tracks[signal.Track],
                        Enum.Parse(_direction, signal.AwayIsForward ? "In" : "Out"), placement);
                    continue;
                }

                // The first of two signals before one switch is not listed in its group, so DV Signals looks past it to the second.
                if (signal.Port == 0)
                {
                    var made = Create(_junctionController, instance, junction, null, placement);
                    (signal.Advance ? advance : facingSignals).Add(made);
                    continue;
                }

                // The block of a trailing signal starts on the junction's own leg track.
                var leg = _world.Tracks[_world.Layout.Switches[switchIndex].Ports[signal.Port].Track];
                var controller = Create(_trackController, instance, leg, Enum.Parse(_direction, "In"), placement);
                if (signal.Advance) advance.Add(controller);
                else trailing.Add(controller);
            }

            if (junction == null) return;

            var constructor = _group.GetConstructors().First(c => c.GetParameters() is [_, _, var last]
                                                                 && last.ParameterType.IsInstanceOfType(trailing));
            var group = constructor.Invoke([junction, facingSignals.Count > 0 ? facingSignals[0] : null, trailing]);
            registry.Add(junction, group);
            // The group only lists the signals DV Signals finds, but the others show its switch all the same.
            foreach (var controller in advance) controller.GetType().GetProperty("Group")!.SetValue(controller, group);
        }

        /// <summary>
        /// DV Signals' own kind of distant: it takes the announced signal as its next one, changes with it, and ends no block.
        /// </summary>
        public void AddDistant(IList distants, PlannedDistant distant, RouteReach home, string name)
        {
            var track = _world.Tracks[distant.Track];
            var point = _world.Points[distant.Track].GetValue(distant.Point);
            var (instance, placement) = Instantiate(PackBuilder.Distant, track, point, distant.Point, distant.AwayIsForward);

            var visual = ((Component)instance).GetComponentInChildren<SignalVisual>(true);
            var controller = Controllers[distant.Home];
            var homeVisual = ((Component)controller.Get("Definition")!).GetComponentInChildren<SignalVisual>(true);
            visual.Announce(homeVisual, SignalReach.OfDistant(home));
            visual.gameObject.AddComponent<HudLabel>().Text = $"{name} distant";

            var constructor = _distantController.GetConstructors().Single();
            distants.Add(constructor.Invoke([instance, controller, placement, (float)distant.Distance, false]));
        }

        /// <summary>
        /// Intermediate signals. DV Signals knows no blocks inside a track, so to it they are plain controllers without one, and
        /// <see cref="AbsBlocks" /> says what they show.
        /// </summary>
        /// <returns>The game objects' markers, by line and then in the order a train comes to them.</returns>
        public List<AbsMarker[]> AddIntermediates(List<PlannedLine> lines, bool[] homeDiverging, bool[] homeAheadDiverging,
                                                bool[] homeRestricting, bool[] homeAheadRestricting, int states)
        {
            var type = Reflect.Find("Signals.Game.Controllers.BasicSignalController");
            var used = new HashSet<string>();
            var added = new List<AbsMarker[]>();

            for (var line = 0; line < lines.Count; line++)
            {
                var markers = new AbsMarker[lines[line].Signals.Count];
                for (var k = 0; k < markers.Length; k++)
                {
                    var signal = lines[line].Signals[k];
                    var track = _world.Tracks[signal.Track];
                    var point = _world.Points[signal.Track].GetValue(signal.Point);
                    var (instance, placement) = Instantiate(PackBuilder.Intermediate, track, point, signal.Point, signal.AwayIsForward);
                    var definition = (SignalControllerDefinition)instance;
                    definition.gameObject.AddComponent<OwnSignal>();

                    var marker = markers[k] = definition.gameObject.AddComponent<AbsMarker>();
                    (marker.Line, marker.Index) = (line, k);

                    var reach = RouteReach.Intermediate;
                    if (states == 4) reach |= RouteReach.FourState;
                    if (k == markers.Length - 1 && homeDiverging[line]) reach |= RouteReach.HomeDiverging;
                    if (k == markers.Length - 2 && homeDiverging[line]
                        || k == markers.Length - 1 && homeAheadDiverging[line]) reach |= RouteReach.AheadDiverging;
                    if (k == markers.Length - 1 && homeRestricting[line]) reach |= RouteReach.StraightToRestricting;
                    if (k == markers.Length - 2 && homeRestricting[line]
                        || k == markers.Length - 1 && homeAheadRestricting[line]) reach |= RouteReach.AheadRestricting;

                    var name = $"{lines[line].Origin} {signal.Number}";
                    var unique = name;
                    for (var n = 2; !used.Add(unique); n++) unique = $"{name} ({n})";

                    var visual = definition.GetComponentInChildren<SignalVisual>(true);
                    visual.Number(lines[line].Origin, signal.Number);
                    visual.Limit(reach);
                    visual.gameObject.AddComponent<HudLabel>().Text = unique;

                    var controller = Create(type, instance, placement);
                    controller.Set("NameOverride", unique);
                    // There is no block to reserve.
                    foreach (var made in (IEnumerable)controller.Get("Signals")!) made.Set("AllowReserving", false);
                }

                added.Add(markers);
            }

            return added;
        }

        /// <summary>Takes back the controllers made so far.</summary>
        public void Remove()
        {
            foreach (var controller in Controllers) controller.Get("Destroy");
        }

        private (object Instance, object Placement) Instantiate(PlannedSignal signal, bool restricting)
        {
            var definition = PackBuilder.Definition(_pack, signal.Dwarf, signal.Routes, restricting);
            var track = _world.Tracks[signal.Track];
            var point = _world.Points[signal.Track].GetValue(signal.Point);
            var made = Instantiate(definition, track, point, signal.Point, signal.AwayIsForward);
            var instance = (SignalControllerDefinition)made.Instance;
            instance.gameObject.AddComponent<OwnSignal>();
            // A style wider than the rules count with keeps the distance it was made for.
            var offset = signal.Dwarf ? (float)signal.Offset : Mathf.Max((float)signal.Offset, Mathf.Abs(instance.Offset));
            StandAt(instance, offset);
            return made;
        }

        private static void StandAt(SignalControllerDefinition instance, float distance)
        {
            var offset = Mathf.Sign(instance.Offset) * distance;
            instance.transform.position += instance.transform.right * (offset - instance.Offset);
            instance.Offset = offset;
        }

        private (object Instance, object Placement) Instantiate(SignalControllerDefinition definition, object track, object point,
                                                                int index, bool awayIsForward)
        {
            var forward = (Vector3)point.Get("forward")!;

            var instance = _instantiate.Invoke(null,
                [definition, point.Get("position"), awayIsForward ? forward : -forward, false, track]);
            var placement = Activator.CreateInstance(_placement, track,
                Enum.Parse(_direction, awayIsForward ? "Out" : "In"), index, Convert.ToDouble(point.Get("span")), false);

            return (instance, placement);
        }

        private object Create(Type type, params object?[] arguments)
        {
            var controller = type.GetConstructors().Single().Invoke(arguments);
            Controllers.Add(controller);

            // Everything is a main line signal to DV Signals, dwarfs too: blocks end at them.
            SetKind(controller, "Type");
            SetKind(controller, "PrefabType");
            return controller;
        }

        private static void SetKind(object controller, string name)
        {
            var field = controller.GetType().GetField(name, Reflect.INSTANCE)!;
            field.SetValue(controller, Enum.Parse(field.FieldType, "Mainline"));
        }
    }
}
