# Project instructions

- After editing or creating a `.cs` file, run the Rider MCP `reformat_file` tool on it (only the files actually changed in that turn, not the whole project).
- `config.json` is hot-reloaded into `IConfiguration` (see DVDS-23/DVDS-42). Services that need to react to changed values must bind options via `IOptionsSnapshot<T>` or `IOptionsMonitor<T>`, never `IOptions<T>` (which freezes the value for the container's lifetime).
- To check how a .NET/NuGet API or a Derail Valley game assembly actually behaves (e.g. verifying framework/game source instead of guessing), decompile it with the `ilspycmd` tool from the repo's local `dotnet-tools.json` manifest: `dotnet ilspycmd <path-to-dll>`.
- Harmony patches go in the mod project's `Patches/` folder (namespace `<project>.Patches`), and patch files and classes end in `Patch`, e.g. `DivergingRoutesPatch.cs`.
