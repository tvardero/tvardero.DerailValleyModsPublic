Chat is sent over the LiteNetLib layer, see "Networking.md". Two message visibility levels:

- public - visible to everyone connected;
- whisper - visible only to sender and the targeted recipient. Player-to-player, but also how the server delivers a message to one specific
  recipient (sender = server) - there is no separate server-only channel, a user-only system message is just a whisper from the server.
  Used primarily for command responses, see below.

Chat history is persisted to `chatlog/`, separate from `save/`/`backups/` - see "Deployment and administration/Persistence.md" > "Chat
persistence" for why.

## Commands

Chat messages are parsed server-side for commands and routed to a registered handler. The handler's response is delivered back to the invoking
player only, via a server-sent whisper (see above).

Built-in commands wrap moderation actions (kick, ban, whitelist/blacklist add-remove - see "Identity and administration.md" > "Moderation"), gated
by the same `moderator`/`admin` role checks.

Custom commands: an extension point for registering additional commands beyond the built-ins. (tbd - how this relates to in-process mod support,
see "Modding support/In-process mod.md"; registering a command this way vs. through a future mod-facing API is not yet resolved)
