LiteNetLib is used for packet exchange. Game is built on Unity 2019, which pins LiteNetLib to version 0.9.

On top of raw packet exchange, a topology layer tracking players' proximity needs to be built, so that only nearby events/entities are
streamed to each player (interest management).

## Packet handling pipeline

Incoming/outgoing packets are run through a middleware-style pipeline on the server (comparable to ASP.NET Core's request middleware), rather
than handled by one monolithic dispatcher. Chat parsing/command dispatch (see "Chat and commands.md") is expected to be one stage in this
pipeline, not a special case bolted on separately.

## Server discovery

No server discovery/listing service is planned. Server owners are expected to share connection details themselves (Discord, Reddit,
etc.) - dedicated server will not host or depend on any such service.
