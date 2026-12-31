(tbd documentation)

For heavy-load mods that may even be started on a separate machine to split load. Uses HTTP/WebSocket data streaming, with a reduced set of
capabilities (defined by the API and SignalR hub) compared to in-process mods. May require an additional in-process mod to work alongside it as a
data accessor.