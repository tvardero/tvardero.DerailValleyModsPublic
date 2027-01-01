> **Disclaimer:** these are unofficial notes, not made or endorsed by the developers of Derail Valley or the authors of DV Signals. They come from reading decompiled game code and the DV Signals source, and may contain mistakes. No game or mod version was recorded, so an update may have made parts of them outdated.

Findings from decompiling the base game (`Assembly-CSharp.dll`, `DV.RailTrack.dll`, `DV.PointSet.dll`, via `ilspycmd`) and reading the `dv-signals` mod source, while figuring out how signaling and track occupancy work. Base-game findings are from decompiled source (ground truth); the rest is mod code (`Signals.Game`/`Signals.Common`) layered on top.

## Track geometry and topology (base game)

- Each `RailTrack` (`DV.RailTrack.dll`) is a `MonoBehaviour` with `[RequireComponent(typeof(BezierCurve))]` — **exactly one** `BezierCurve` per `RailTrack`. A long visible stretch of rail in the world is actually many short `RailTrack` GameObjects chained end-to-end, each with its own curve.
- The curve is resampled into an `EquiPointSet` (`DV.PointSet.dll`) — equally-spaced points with position/forward/up/span, cached per-track in a static `Dictionary<RailTrack, EquiPointSet>`. `RailTrack.GetKinkedPointSet()` additionally perturbs these points slightly based on `railType.kinkScale/kinkFrequency/...` — this is cosmetic track-wear jitter, not related to derailment physics.
- **Tracks don't always start/end at junctions.** Each `RailTrack` end is either:
  - `inJunction`/`outJunction` — an actual `Junction` (switch), or
  - `inBranch`/`outBranch` — a direct `Junction.Branch{RailTrack track, bool first}` reference straight to the neighboring `RailTrack`, no `Junction` object involved at all.
  - Most segment-to-segment boundaries are plain direct branch links; `Junction` only exists where the graph genuinely forks.
- **`Junction` itself has no curve.** It's just a `Transform` position holding one `inBranch` and a `List<Branch> outBranches`. Each `Branch`'s node is literally `track.curve[0]` or `track.curve.Last()` — the endpoint of an independently-curved `RailTrack`. So a junction is the point where 3+ separately-curved track segments' endpoints coincide — never a single curve split mid-span. `selectedBranch` (a `byte` index into `outBranches`) is the switch state.
- `RailTrack.isJunctionTrack` is true specifically for the segment sitting on the diverging/through side of a junction (`inJunction.outBranches.Any(b => b.track == this)`).
- Bogies walk the graph via `Junction.GetNextBranch()`/`GetAllNextPotentialBranches()`, matching on `(track, first)` against `inBranch`/`outBranches` — there's no way to "jump" junction-to-junction; you always traverse segment by segment.

## Track occupancy (base game)

- Each `Bogie` has a single `RailTrack track` field and walks along it via a `PointSetTraveller` over the track's `EquiPointSet`.
- Every `RailTrack` GameObject lazily gets a `RailTrackBogiesOnTrack` component holding `HashSet<Bogie> bogiesOnTrack`. `Bogie.SetTrack()` removes itself from the old track's set and adds itself to the new one as it crosses segment boundaries. So "is this track occupied" is just "is this HashSet non-empty" — O(1), no raycasting, no polling.
- `RailTrackOnTrackBogiesExtensions.BogiesOnTrack(RailTrack)` is the accessor; lazily adds the component if missing.

## Signal aspect selection (mod: `Signals.Game`)

- `Signal.UpdateAspect()` (`Signals.Game/Signal.cs`) walks `AllAspects[]` **in priority order** and applies the **first** aspect whose `MeetsConditions()` returns true; turns off if none match.
- Aspects are small composable condition classes (`Signals.Game/Aspects/*`): `TrainDetectedAspect`, `TrackReservedAspect`, `JunctionBranchAspect` (through/diverging/specific branch), `MaxSpeedAspect`, `IsNextAspectAspect` (look-ahead), etc. `CombinationAspect` AND/ORs a list of sub-aspects (`Definition.Any ? Any() : All()`).
- `TrackBlock` (mod concept, not a game concept) = the run of `RailTrack` segments between two signals, built by `TrackWalker` walking `inBranch`/`outBranch`/junction links until it hits a signal, dead end, or self-loop. `ExtraTracks` = sibling junction branches, so a diverging train is still counted as occupying the block.
- `TrackBlock.IsOccupied()` ORs occupancy across `Tracks` + `ExtraTracks`. Per-track occupancy (`TrackChecker.IsOccupied`) combines: bogie presence (above), a precomputed Bezier-curve-intersection map for tracks that cross in 3D without being logically connected (checked via `Physics.OverlapCapsule` on the train layer, or by checking the intersecting track's bogies), and manual overrides (`TrackChecker.MarkTrackAsOccupied`/`ClearTrack`).

## "Max speed" in the mod is advisory only, not physically enforced

`Signals.Game/Railway/SpeedCalculator.cs` computes a display/signal-aspect speed limit purely from curve geometry — **the base game has no native per-track speed-limit field**:

- Yard/station tracks get a flat cap (50 or 30 km/h depending on ID).
- Otherwise it samples `BezierHelper.GetCurvature()` along ~500m from each end of the track, takes the tightest radius found (+10m fudge), and maps radius → speed via a step lookup (`TrackUtils.GetSpeedLimit`: <50m→10, <70→20, <95→30, <130→40, <170→50, <230→60, <360→70, <700→80, <900→90, <1200→100, else 120).
- The junction's own short switch-blade `RailTrack` segment (`isJunctionTrack`) is explicitly skipped from this calculation (`MaxSpeedAspect`, `SpeedLimitDisplay`) — its curve geometry is too short/artificial to sample meaningfully.
- This number is informational for players/signal aspects. **It is not wired into any actual derail check** — see below.

## How overspeeding on curves actually derails you (base game)

This is *not* a geometric "left the rails" event — bogies are kinematically pinned to their track's spline via a `PointSetTraveller` and can't physically leave it that way. Derailing from cornering too fast is a separate **stress-buildup system**, `TrainStress` (on `TrainCar`, decompiled from `Assembly-CSharp.dll`):

- `TrainStress` rigs a tiny dummy rigidbody ("`[stress dingleberry]`", mass 10, no gravity) to the car's real rigidbody via a second `ConfigurableJoint` (rotation locked, linear motion limited). This joint doesn't drive anything — it exists purely to measure `cj.currentForce`: however much force the physics solver needs to keep the car's rigidbody following the path its (separately, rigidly track-pinned) bogies dictate. Cornering too fast for the curve's radius is exactly when this force spikes (centripetal mismatch).
- Every `FixedUpdate`:
  1. `stress = |cj.currentForce| * 0.01`, smoothed over 0.1s.
  2. If `stress > DerailStressThreshold` (**0.021** default) **and** speed `> DerailMinVelocity` (**10 km/h** default): `derailBuildUp += dt * stress * DerailBuildUpMultiplier (0.65 default)`.
  3. `derailBuildUp` always decays: `derailBuildUp -= dt * 90 * (derailBuildUp / 32)` — easing off speed/stress lets it drain back down instead of derailing.
  4. If `derailBuildUp > DerailBuildUpThreshold (0.6 default)` **and** `Random.value < DerailRandomChance` **and** still above the min-velocity gate → `car.Derail()`.
- `DerailRandomChance` defaults to **2.0** in `GameParams`, but `Random.value` only returns `[0,1]` — so by default that check is unconditionally true. Once buildup crosses 0.6, derailment is effectively guaranteed, not probabilistic (the field exists for mods/difficulty tuning to make it genuinely a chance below 1).
- Separately, an *instantaneous* damage path exists: if a single tick's force spike alone gives `stress-before-scaling > 1`, `StressDamage` fires directly (proportional damage), independent of the buildup counter — no derail, just damage.

**Net effect:** there's no single "guaranteed derail speed." It's curve-tightness-dependent and time-integrated — a moderate but sustained overspeed through a long curve can derail you just as surely as a brief severe overspeed through a sharp one, because what matters is the accumulated `stress` integral crossing 0.6, not an instantaneous speed/radius check. Below 10 km/h you can never derail this way at all.

## Identifying tracks and junctions in the world (base game)

Neither `RailTrack` nor `Junction` has a GUID — identity is fundamentally tied to Unity scene hierarchy (name/path), and the two use different schemes.

**`RailTrack`** has no dedicated ID field. Identity is the GameObject's `name`:
- `RailTrackRegistryBase.GetTrackWithName(string)` looks up by exact GameObject name.
- For **yard/station tracks**, the name *is* a structured ID: `DV.Logic.Job.TrackID` (`yardId-subYardId-orderNumber-trackType`, e.g. `CAN-D-01-I`), reachable via `track.LogicTrack().ID` through `RailTrackRegistry`'s `Track↔RailTrack` dictionaries. `TrackID.RailTrackGameObjectID` is literally `"[Y]_[yardId]_[subYardId-orderNumber-trackType]"` — baked straight into the GameObject name.
- For plain **mainline track** not part of any yard, the ID fields are placeholders (`#Y`/`#S`/`#T`, `TrackID.IsGeneric()` returns true) — no meaningful semantic identity, just whatever name the level's track-editor tool assigned.

**`Junction`** carries a `junctionData` struct (`junctionId` int, `junctionIndex` int, `junctionIdLong` string with a `"W-"`/`"S-"` world/station prefix, `position`). This feeds the in-game "Junction Map" booklet (`DV.Items.JunctionMap`, baked via `JunctionGeneratedDataRuntime`) — the player-facing remote-switching UI that maps a touched grid cell back to a real `Junction`.

Save-game persistence of switch state does **not** use `junctionData` at all — `JunctionsSaveManager` saves/restores `selectedBranch` by plain **positional index** into `RailTrackRegistryBase.OrderedJunctions` (`GetComponentsInChildren<Junction>()` order under `[railway]`). To guard against loading a save made on a different track layout, it also stores an MD5 hash of all junctions' ordered GameObject paths (`JunctionsHash`); on mismatch it logs a warning and skips restoring switch states rather than risk applying indices to the wrong junctions. Tracks have the same guard (`TracksHash`).

Practical takeaway: a track is found by GameObject name (meaningful for yard tracks, arbitrary for mainline) or by iterating `RailTrackRegistryBase.AllTracks`/`OrderedRailtracks`; a junction is found via `junctionData.junctionId`/`junctionIndex` for map-UI purposes, or by array index into `OrderedJunctions` for anything save-compatible. Neither survives a level/mod change to track layout gracefully — that's exactly what the hash check exists to catch.

## Source references

- Mod: `Signals.Game/Signal.cs`, `Signals.Game/Aspects/*`, `Signals.Game/Railway/TrackBlock.cs`, `Signals.Game/Railway/TrackChecker.cs`, `Signals.Game/Railway/SpeedCalculator.cs`, `Signals.Game/Railway/TrackUtils.cs`.
- Game (decompiled): `RailTrack`, `Junction`/`Junction.Branch` (`DV.RailTrack.dll`), `Bogie`, `RailTrackBogiesOnTrack`/`RailTrackOnTrackBogiesExtensions`, `TrainCar`, `TrainStress`, `GameParams`, `RailTrackRegistryBase`/`RailTrackRegistry`, `JunctionsSaveManager`, `DV.Items.JunctionMap`, `DV.Logic.Job.TrackID` (`Assembly-CSharp.dll`), `EquiPointSet`/`PointSetTraveller` (`DV.PointSet.dll`).
