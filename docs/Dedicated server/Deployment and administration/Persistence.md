Live database files are stored in the `save/` folder, backups in the `backups/` folder (see "Configuration and deployment.md" for full
directory layout).

- general server data (kick/ban list, player progress per account, etc.) - SQLite file;
- rail graph - a different database type, needs to be a graph database for fast read/write (tbd - which engine);
- mods are free to store their own data however they like, as long as it stays under `save/`.

Multiple EF Core `DbContext`s exist side by side, not one shared context: general server data has its own, the rail graph store is a
different database engine entirely (so not EF-mapped the same way, if at all), and mods are free to bring their own `DbContext`/storage
mechanism for their own data. Nothing should assume there's a single context or a single database file under `save/`.

## Chat persistence

Chat history (see "Chat and commands.md") is stored in `chatlog/`, outside `save/`/`backups/`. It's a continuous, append-only record and is
never rolled back - restoring `save/` from a backup must not make past chat messages vanish. (tbd - storage format, see "Configuration and
deployment.md" for the folder)

## Caching

FusionCache is used to cache reads against the SQLite store above. In-memory only - the dedicated server is a single process, not a
horizontally scaled set of instances, so there's no distributed cache/backplane to wire up. (tbd - which specific reads get cached and
eviction/invalidation strategy - not yet decided)

## Backups

`backups/` folder receives an automatic backup every 5 minutes (configurable). Autosaves are thinned by age tier rather than kept as a flat
window: each autosave gets a permanent, incrementing sequence number when it's taken, and an autosave `a` ticks behind the newest one
survives unconditionally while young (`a` less than a configurable growth factor, default 3), then as it ages into each next tier
(`growthFactor^k` ticks old) it must be divisible by `growthFactor^k` to survive that tier. That divisibility test is a fixed property of
the autosave's own sequence number, so a given autosave's retention decision is stable and never flips just because a newer autosave was
taken - unlike a scheme based on an autosave's position among current survivors, where every survivor's classification would get
recomputed (and could flip) on every single tick. Density near the present stays high; density further back shrinks logarithmically, so
retained count grows very slowly even over a long server uptime. A configurable hard cap (default 30) still applies on top, so retention
can never grow unbounded. Additionally, an unlimited number of manually named saves can be kept - these are never thinned or counted
against the cap.

Every backup is a single `.zip` file under `backups/` - the `.db` file(s) it copied are staged under `temp/` and zipped up, so no bare
`.db`/`-wal` files ever sit directly in `backups/`. Autosave zips are named `autosave-NNNNNN-<timestamp>.zip`, where `NNNNNN` is the
autosave's permanent sequence number; pruning parses the number straight out of the file name, so no separate metadata file is needed.
Manual backups are just named `<name>.zip` and are prohibited from starting with `autosave-` (case-insensitively), so a manually-named
backup can never be mistaken for a prunable autosave, and an autosave's name can never collide with one.

On graceful shutdown, one final autosave is taken before the process exits (configurable, on by default) - so there's usually a snapshot
from right before the server stopped - but without running the pruning step, so shutdown doesn't do extra file-system work. That exit
backup is skipped if a backup was already in flight when shutdown began (the periodic loop already did what it could), or if any backup -
autosave or manual - was taken within the last minute, since it would be practically identical. It's also bounded by the host's own
shutdown deadline, so a slow or forced shutdown cancels it rather than hanging the process.

Backups of the SQLite file(s) must go through SQLite's Online Backup API (`Microsoft.Data.Sqlite`'s `SqliteConnection.BackupDatabase`), not
a plain file copy - a raw copy of a live database can grab a torn/inconsistent snapshot (worse under WAL mode, where live state is split
across the `.db` and `-wal` files). With WAL mode enabled, the Backup API copies page-by-page without blocking writers for the full
duration - the server does not need to pause to take a backup.

The manually-named save mechanism exists (a backup can be created on demand by name), but isn't wired to an admin trigger yet - CLI/dashboard/
chat commands are tracked separately (see "Admin interfaces" in "Identity and administration.md").
