# tvardero.DerailValleyModsPublic

Repository for Derail Valley mods I made for public.

## Installation and usage

### US Signals

American style signals, controlled by [DV Signals](https://github.com/WhistleWiz/dv-signals). Early version: route signalling only,
no speed signalling yet.

Requirements: Unity Mod Manager and DV Signals 1.1.3. The [Multiplayer](https://www.nexusmods.com/derailvalley/mods/1070) and
Passenger Jobs mods are supported but not required.

1. Install [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) for Derail Valley.
2. Install DV Signals 1.1.3 and what it requires.
3. Download `tvardero.USSignals-<version>.zip` from [Releases](https://github.com/tvardero/tvardero.DerailValleyModsPublic/releases).
4. Drop the zip onto the Mods tab of Unity Mod Manager.

## Documentation

Everything else is in the [wiki](https://github.com/tvardero/tvardero.DerailValleyModsPublic/wiki):

- [Using the mod](https://github.com/tvardero/tvardero.DerailValleyModsPublic/wiki/Using-the-mod)
- [Reading signals](https://github.com/tvardero/tvardero.DerailValleyModsPublic/wiki/Reading-signals)
- [Where signals stand](https://github.com/tvardero/tvardero.DerailValleyModsPublic/wiki/Signal-placement)
- [Adding a rulebook](https://github.com/tvardero/tvardero.DerailValleyModsPublic/wiki/Adding-a-rulebook)
- [Contributing](https://github.com/tvardero/tvardero.DerailValleyModsPublic/wiki/Contributing)

## Build

```bash
dotnet tool restore
dotnet cake                      # packs dist/tvardero.USSignals-<version>.zip
```

Building needs the .NET 11 SDK. No game files are needed to compile. The first build downloads DV Signals from its GitHub release.
