## Configuration

An optional `config.json` is loaded into ASP.NET Core's `IConfiguration`, with hot reload (file changes are picked up without restarting the
server). Services that need to react to changed values must bind their options via `IOptionsSnapshot<T>` or `IOptionsMonitor<T>` rather than
`IOptions<T>` - the latter freezes the value for the lifetime of the DI container and won't observe reloads.

## Directory layout

- `server-mods/` - in-process/HTTP-transport mods loaded by the server itself, see "Modding support/In-process mod.md" and
  "Modding support/HTTP transport mod.md";
- `client-mods/` - client-side mods the server can serve to a connecting client on request (tbd - request/download mechanism);
- `save/` - live database files, see "Persistence.md";
- `backups/` - autosaves and manually named saves, see "Persistence.md";
- `temp/` - temporary files, including log files, see "Observability.md";
- `crash/` - zipped archives of the log file(s) from `temp/`, written on an unhandled exception, see "Observability.md";
- `chatlog/` - chat history, see "Persistence.md" (tbd - storage format, e.g. flat append log vs. its own SQLite file). Lives outside
  `save/`/`backups/` on purpose: it's a continuous record that must survive a `save/` rollback to a backup, not something that gets rolled
  back along with it.

## Deployment

Dedicated server is a framework-dependent (not self-contained) .NET app. Operator downloads it, configures it, and runs it via `dotnet`.
