(tbd documentation)

Loaded via reflection (find a marker interface, call method); allows listening to the packet pipeline and interacting with services from the IoC
container.
Shares the same compute resources as dedicated server.

## Startup sequence

1. in-process mods are discovered, after core services are registered but before DI container is built (core services should prefer
   `.TryAdd...` registrations, to allow mods to override them);
2. mods may register new types into the DI container;
3. container is built;
4. API middleware pipeline is configured;
5. mods are notified "before-start";
6. server starts, core and custom `IHostedService`s begin executing - dedicated server itself is built on top of `IHostedService`s.

In-process mods are not sandboxed. HTTP-transport mods are limited to whatever the HTTP/WebSocket API contract exposes, see
"HTTP transport mod.md".