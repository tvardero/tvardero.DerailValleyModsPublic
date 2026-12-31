Join flow: auth -> version check -> mod list check -> initial world state sync.

## Mod list check

Mods that change world state (track and switches layout) cannot be client-only, and are version-fixated. Upgrading such a mod requires admin
to reupload the world image file, see "World model provisioning.md".

Client-side mods the client is missing or has the wrong version of may be requested/downloaded from the server's `client-mods/` folder, see
"Configuration and deployment.md" (tbd - request/download mechanism).

## Entity creation/removal

Entities created or removed (by host or by clients) are notified to everyone else, and recorded in world data on host.
