# SotF Mods Launcher Server

**Put your Sons of the Forest server in front of every player using the SotF Mods Launcher, and let them join it,
mods included, in one click.**

Install this mod on your dedicated server, or in your own game if you host for friends. Your server then appears in
the launcher's **FEATURED** tab, at the top of the server list, with:

- 🖼️ your own picture and icon;
- ✨ a styled title and a MOTD with colours and animated effects;
- 📝 a description, languages, tags, and Discord and website links;
- 👥 how many people are playing, and who;
- 📦 **your modpack**: players who press JOIN get exactly the mods and versions your server runs, in a profile of
  their own, and connect. No "which mods do I need?" messages, no version mismatches.

It works on **dedicated servers** and for **players who host** a public game.

> **What is the SotF Mods Launcher?** A free, Minecraft-style launcher for Sons of the Forest: mods, modpacks,
> profiles and a server browser in one menu. → [github.com/ChoqueCastroLD/sotf-mods-launcher](https://github.com/ChoqueCastroLD/sotf-mods-launcher)

---

## Quick start: dedicated server

1. Install [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6 on the server, if it isn't there yet.
2. Copy `LauncherServer.dll` **and** the `LauncherServer` folder into the server's `Mods` folder.
3. In `dedicatedserver.cfg`, set `"LanOnly": false`. LAN-only servers are never listed, because nobody outside
   your network could join them.
4. Start the server once. The mod creates `Mods/LauncherServer/server.json`.
5. Edit `server.json` (title, MOTD, picture… see below), then restart the server.

Within about a minute your server shows in the launcher's FEATURED tab. Check it with the `listing_status`
console command, or look for `[LauncherServer] listed on sotf-mods.com` in the server log.

## Quick start: hosting from your game

1. Put `LauncherServer.dll` and the `LauncherServer` folder in your game's `Mods` folder (or install the mod from
   the launcher's MODS page).
2. Host a **public** game. Friends-only and private games are never listed.
3. Optional: edit `Mods/LauncherServer/server.json`. To never list your hosted games, set
   `"listHostedGames": false`.

Your game is listed while you host it and taken off as soon as you go back to the title screen.

---

## server.json

A ready-made example. Put `banner.png` and `icon.png` next to `server.json` in `Mods/LauncherServer/`.

```json
{
  "enabled": true,
  "listHostedGames": true,
  "name": "Wild Isle PvE",
  "title": "<gradient=#ff3b3b,#ffb03b><b>WILD ISLE</b></gradient> PvE",
  "motd": "<rainbow>Weekly events</rainbow> · friendly community\nNew players welcome!",
  "description": "A relaxed PvE server.\n\nBase building, weekly events and a helpful Discord.",
  "languages": ["en", "es"],
  "tags": ["pve", "events", "building"],
  "discord": "https://discord.gg/yourinvite",
  "website": "https://example.com",
  "image": "banner.png",
  "icon": "icon.png",
  "showPlayerNames": true,
  "optionalMods": [],
  "hiddenMods": []
}
```

| Field | What it does |
|---|---|
| `enabled` | `false` keeps the server off the list. |
| `listHostedGames` | For players who host: `false` never lists your game. |
| `name` | Plain name, used in searches. If empty, the server's own name is used. |
| `title` | The big line in the list: up to 64 visible characters, with [markup](#markup). |
| `motd` | Up to 2 lines of 120 characters, with markup. Use `\n` for the second line. |
| `description` | Up to 2000 characters, with markup and line breaks (`\n`). Shown in the server's details. |
| `languages` | Up to 3 codes: `en`, `es`, `de`, `pt`, `ru`, `fr`, `pl`, `zh`, `ja`… Used by the language filter. |
| `tags` | Up to 8 tags, for example `pve`, `pvp`, `events`, `hardcore`, `building`, `roleplay`. |
| `discord` | A `https://discord.gg/…` or `https://discord.com/invite/…` link. |
| `website` | Any `https://` link. |
| `image` | The picture file in this folder: png, jpg or webp, up to 4 MB, shown 16:9 (1280×720 looks great). |
| `icon` | The icon file: square, up to 1 MB. |
| `showPlayerNames` | `false` shows only the player count, not the names. |
| `optionalMods` | Mod ids players don't need in order to join (for example client-side extras). They still come with INSTALL MODPACK. |
| `hiddenMods` | Mod ids left off the list entirely (for example admin tools). |

After editing, restart the server, or run `listing_now` in the console. If something is wrong, the log says which
field and why, and the server stays unlisted until it is fixed.

### Markup

The title, MOTD and description accept:

| Markup | Effect |
|---|---|
| `<b>`, `<i>`, `<u>`, `<s>` | bold, italic, underline, strikethrough |
| `<color=#ff8800>` | colour |
| `<gradient=#ff3b3b,#ffb03b>` | gradient (2 to 4 colours) |
| `<rainbow>` | cycling rainbow colours |
| `<wave>`, `<pulse>`, `<shake>` | animated motion |
| `<glow=#66ccff>` | glowing halo |
| `<typewriter>` | letters appear one by one |

Close every tag: `<rainbow>Weekly events</rainbow>`. Minecraft-style codes work too: `&a` green, `&c` red,
`&l` bold, `&r` reset, and so on.

---

## What players see

1. They open **MULTIPLAYER › JOIN A GAME** in the launcher. Your server is in **FEATURED**, at the top of **ALL**,
   with your picture and title.
2. The details list your required and optional mods, and whether they already have them.
3. **JOIN** downloads the exact versions into a profile for your server (their other profiles are not touched)
   and connects. If there is a password, it is asked once.
4. They can also **♥ favorite** your server, or **pin** it so their title page shows **PLAY ON <your server>**.

## Console commands (F1)

| Command | What it does |
|---|---|
| `listing_status` | Shows whether the server is listed, and the last problem if there was one. |
| `listing_now` | Sends an update right away, for example after editing `server.json`. |
| `listing_stop` | Takes the server off the list until `listing_now` or a restart. |

---

## Privacy and how it works

- While the game is hosted, the mod sends a small update to sotf-mods.com every minute: the name, the player count
  (and names, unless you turn them off), the game mode, whether there is a password, and the mods with their
  versions.
- The picture and icon are uploaded only when they change.
- When the server stops or goes back to the title screen, it is taken off the list. If it crashes, it drops off by
  itself after about 2 minutes.
- **Your password is never sent.** Only "has a password" is shown.
- The mod never sends your server's address. sotf-mods.com sees it from the connection, like any website does, so
  players can connect. For a player hosting a game, the address is never stored or shown.
- `Mods/LauncherServer/state.json` holds your server's id and its secret token. **Don't share it.** Deleting it
  makes the server register again as a new one.

## FAQ

**My server doesn't show up.**
- Run `listing_status`, or read the server log lines starting with `[LauncherServer]`.
- Check that `"LanOnly"` is `false` in `dedicatedserver.cfg` and that `enabled` is `true` in `server.json`.
- Allow up to a minute after start.
- For a hosted game: the game must be public, not friends-only or private.

**My picture doesn't show.**
- Check the file name in `image` and the format: png, jpg or webp, up to 4 MB.
- The log says if the picture was refused.

**Do players need this mod?**
No. Only the server, or the player who hosts, needs it. Players only need the SotF Mods Launcher to see the FEATURED
list and join in one click. Anyone can still join your server the normal way.

**Does it affect performance?**
No. Once a minute it sends one small web request from a background thread. Each frame it only checks a timer.

**Can I list several servers from one machine?**
Yes. Each server folder has its own `Mods/LauncherServer`, with its own `server.json` and `state.json`.

---

## Building

Needs the .NET 6 SDK and a game with RedLoader installed. Set `GameDir` in `LauncherServer.csproj` if your game is
elsewhere, then run `dotnet build -c Release`. The zip ends up in `ReleaseBuild/`.

## License

MIT
