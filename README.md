# SotF Mods Launcher Server

Lists your Sons Of The Forest dedicated server, or the game you host, on [sotf-mods.com](https://sotf-mods.com/). In the SotF Mods Launcher it then shows as **FEATURED**, with:

- a picture and an icon;
- a styled title and a MOTD with effects;
- a description, languages and tags;
- who is playing;
- its modpack: players get the exact mod versions and join in one click, or install the whole modpack.

Works on dedicated servers and for players who host. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Install

Put `LauncherServer.dll` and the `LauncherServer` folder in the `Mods` folder:
- of the dedicated server;
- or of the game of the player who hosts.

The first start writes `Mods/LauncherServer/server.json`. Edit it, then restart.

## server.json

| Field | What it is |
|---|---|
| `enabled` | `false` keeps the server off the list. |
| `listHostedGames` | For players who host: `false` never lists your game. Friends-only and private games are never listed. |
| `name` | Plain name. If empty, the server's own name is used. |
| `title` | Up to 64 visible characters, with the markup below. |
| `motd` | Up to 2 lines of 120 characters, with the markup below. |
| `description` | Up to 2000 characters, with the markup below and line breaks (`\n`). |
| `languages` | Up to 3 codes: `en`, `es`, `de`, `pt`, `ru`, `fr`, `pl`, `zh`, `ja`… |
| `tags` | Up to 8 tags: `pve`, `pvp`, `events`, `hardcore`… |
| `discord` | Must be a `https://discord.gg/…` or `https://discord.com/invite/…` link. |
| `website` | Must be a `https://` link. |
| `image` | The picture file in this folder: png, jpg or webp, up to 4 MB, shown 16:9. |
| `icon` | The icon file: up to 1 MB, square. |
| `showPlayerNames` | `false` hides who is playing. |
| `optionalMods` | Mod ids players don't need to join. They still come with INSTALL MODPACK. |
| `hiddenMods` | Mod ids left off the list. |

### Title, MOTD and description markup

| Markup | Effect |
|---|---|
| `<b>`, `<i>`, `<u>`, `<s>` | bold, italic, underline, strike |
| `<color=#ff8800>` | colour |
| `<gradient=#ff3b3b,#ffb03b>` | gradient (2 to 4 colours) |
| `<rainbow>`, `<wave>`, `<pulse>`, `<shake>` | animated colour or motion |
| `<glow=#66ccff>` | halo |
| `<typewriter>` | letters appear one by one |

Close every tag, e.g. `<rainbow>Weekly events</rainbow>`. Minecraft codes also work: `&a`, `&l`, `&r`…

## How it works

While the game is hosted, it sends a heartbeat to sotf-mods.com every minute. The heartbeat carries the name, the player count and names, the mode, whether there is a password, and the mods with their versions. Your picture is uploaded only when it changes. When the server stops or goes back to the title screen, it is taken off the list. If it crashes, it drops off by itself after about 2 minutes.

- The server's address is never sent: sotf-mods.com sees it from the connection, as any website does.
- A hosted game's address is never stored or shown.
- `state.json` holds the server's id and secret token. Don't share it.

Console (F1): `listing_status`, `listing_now`, `listing_stop`.

## Status

sotf-mods.com already lists servers with their name, mode, players, password and mods. The picture, styled title, MOTD, languages, tags and player names are sent too, and show in the launcher as soon as the site finishes storing them (rolling out).

## Building

Needs the .NET 6 SDK and a game with RedLoader installed. Set `GameDir` in `LauncherServer.csproj` if your game is elsewhere, then `dotnet build -c Release`. The zip ends up in `ReleaseBuild/`.

## License

MIT
