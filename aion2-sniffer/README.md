# aion2-sniffer

Passively reads AION 2's server-to-client traffic through Npcap and keeps the bot's `/energy` tracker in
sync with your live Odyle Energy and Nightmare tickets. It only reads packets and never sends anything to the
game.

## Setup

1. Install Npcap with "WinPcap API-compatible mode" (and "Support loopback traffic" if you use a VPN or
   ping reducer).
2. Copy `example.appsettings.json` to `appsettings.json` next to the exe and fill in:
   - `Sniffer:Sync:ApiKey`: the same value as `ResourceSync:ApiKey` in the bot's config
   - `Sniffer:Sync:BaseUrl`: the bot's `ResourceSync:Urls`
   - `Sniffer:CharacterNames`: map in-game names to tracker names when they differ
3. Add each character to the bot once with `/energy add`. Updates for characters the bot doesn't know are
   ignored (404), and manual `/energy` commands keep working for everyone else.
4. `dotnet publish -c Release -o publish`, then run `publish/Aion2Sniffer.exe`.

## Options

- `--debug-tickets` logs every raw `0B 61` / `0C 61` ticket record, to map more ticket IDs
- `--dry-run` logs updates instead of sending them
- `--pcap <file>` replays a capture (implies `--dry-run`)
- `--list-devices` shows capture devices for `Sniffer:Capture:DeviceFilters`

## Running in the background

Create a Task Scheduler task that triggers "At log on", runs
`cmd /c "C:\path\to\publish\Aion2Sniffer.exe >> C:\path\to\publish\sniffer.log 2>&1"` and is set to
"Run whether user is logged on or not" so no window shows. When the game isn't running, it just waits.

## Bot side

The bot exposes `POST /api/resources/sync` (header `X-Api-Key`) when `ResourceSync:ApiKey` is set. On the
Pi, the bot needs the ASP.NET Core runtime (`dotnet --list-runtimes` should show `Microsoft.AspNetCore.App
10.x`) unless it is published self-contained, and port 5080 must be reachable from the PC.
