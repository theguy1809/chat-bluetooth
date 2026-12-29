# Bluetooth Chat 1.11

A Windows chat, file-transfer and mini-game app that works over classic Bluetooth RFCOMM.
No Wi-Fi, router or internet connection is needed for chatting, files or games. Two PCs — or
one PC with the built-in **Demo Peer** — can chat in a public room, open private chats, send
files up to 10 MB, and play **Chess**, **Caro**, **Tag** or **Sabotage**.

Built with C# / WinForms on .NET 8. Ships as a single self-contained `BluetoothChat.exe` for
Windows 10/11 x64, so there is no runtime or installer to install. Version 1.11 keeps the
Apple-inspired monochrome interface, the five-stop Demo Peer chess difficulty slider, and adds
chess pre-moves: plan your next move while the opponent is thinking and it is played
automatically if it is still legal.

## Download and run

1. Download `BluetoothChat-1.11-win-x64.exe` from
   [Releases](https://github.com/theguy1809/chat-bluetooth/releases/latest).
2. Double-click it. Windows SmartScreen may ask for confirmation because the exe is not
   code-signed.
3. Pair the two PCs once in Windows Bluetooth settings (or use **Scan Devices** →
   **Pair Selected** in the app), then start the app on both machines.

No admin rights, no .NET installation and no network access are required for Bluetooth chat.

## Auto-update

- About two seconds after launch the app asks GitHub for the latest release. If it is offline
  the failed check is ignored silently.
- If a newer version exists, the single-file exe is downloaded in the background to
  `%LocalAppData%\BluetoothChat\updates`. The download is verified against the release's
  SHA-256 digest before it is used.
- The version label at the bottom-right of the top bar changes to **Update vX.Y**. Click it,
  confirm the restart, and the app swaps its own exe with the verified download and reopens.
  Declining keeps the download ready for the next click.
- Clicking the version label at any time checks for updates immediately and reports the result
  in the status bar. A running app re-checks every 6 hours.
- If the install folder is read-only (for example `Program Files`), the updated copy is launched
  from `%LocalAppData%\BluetoothChat\updates` instead.
- Disable the automatic check with `--no-update` or the environment variable
  `BLUETOOTHCHAT_NO_UPDATE=1`. The update check needs internet access to GitHub; chat, file
  transfer and games never do. `BLUETOOTHCHAT_UPDATE_URL` can point the updater at a mirror
  serving the same GitHub release JSON format.

## Features

- **Public room and private chats** — listen and connect at the same time (mesh), up to 8
  peers, with unread badges and per-peer private channels.
- **File transfer** — drag and drop files up to 10 MB; chunked at 32 KB with progress,
  delivery states, and a Retry button on failed cards.
- **Typing indicators** — shown only to peers that advertise the `typing` capability.
- **Monochrome interface** — pure black canvas, layered greys, white key actions, rounded
  cards and pill controls, custom-drawn transcript with emoji picker, link detection, file
  preview cards, high-DPI support and a single-file build.
- **English / Tiếng Việt** — live language toggle in the top bar; remembers your choice.
- **Demo Peer** — a local loopback peer for trying chat, typing, files and all four games on
  a single PC.
- **Games over Bluetooth** — played inside the app over the same paired RFCOMM link.
- **Auto-update** — checks GitHub Releases on startup, downloads and verifies the new exe in
  the background, and installs it after one confirmed restart.

## Games

Click **Games** in the top bar. Choose a tab, pick an opponent (a connected peer or the
**Demo Peer**), then click **Invite**. The host is player 1 and moves first in the board
games; the guest is player 2. Use **Resign** to concede (with confirmation) and **Rematch**
for another round. Closing the game window during a live match resigns it.

**Demo Peer chess difficulty** — with **Chess** selected and the **Demo Peer** as opponent, a
slider beside the status line sets the bot to **Very easy**, **Easy**, **Normal**, **Hard** or
**Boss**. The setting is remembered and can be changed mid-game before the bot's next move.

**Chess pre-moves** — while the opponent is thinking, click one of your pieces and its
destination to queue a pre-move. An arrow shows the queued move; when the opponent moves it
is played automatically if it is still legal, otherwise it is cancelled and you play normally.
Right-click, press **Esc**, or click the selected piece again to cancel while choosing. The
queued pre-move can also be cancelled by clicking any other square on the board.

| Game | Players | Rules |
|---|---|---|
| **Chess** | 2 | Full legal moves: castling, en passant, promotion (auto-queen), check, checkmate, stalemate and K+N vs K insufficient-material draw. Host plays White; guest plays Black. |
| **Caro** | 2 | 15×15 board. Five or more stones in a row wins. Host plays X; guest plays O. |
| **Tag** | 2 | 9×9 board with four wall blocks. The chaser (host) starts bottom-centre; the runner (guest) starts top-centre and cannot step onto the chaser. The chaser wins by landing on the runner; the runner wins by surviving 15 moves. |
| **Sabotage** | 3–6 | Hidden-role game set on Kestrel Station. One player is the saboteur, everyone else is crew. Crew finish tasks or eject the saboteur; the saboteur wins by reaching parity or running the crew out of time. |

### Sabotage

Sabotage is an original hidden-role game for 3–6 players. It is hosted by the player who
invites first; the host runs the match and every other player joins the lobby.

- **Lobby** — the host invites a connected peer, then can invite more peers until there are
  six players. Inviting the **Demo Peer** fills the remaining lobby with local bots (the Demo
  peer plus Pip and Nova, up to the six-player cap) so you can play alone.
- **Map** — nine rooms in a 3×3 grid: Bridge, Reactor, Medbay / Cargo, Hub, Lab / Engine,
  Comms, Armory. Click an adjacent room to move. All players start in the Hub.
- **Crew** — each crew player has three tasks. A bright dot marks rooms with a task for you;
  stand in that room and press **Do task** to play a short symbol sequence. Doing all tasks
  wins for the crew.
- **Saboteur** — the saboteur sees the same task list as a cover, but their tasks do not count
  toward the crew total. Wait for the strike cooldown, click another player in your room to
  select them, then press **Strike**. Crew do not see a body until they enter the room.
- **Bodies and meetings** — anyone who finds a body can press **Report**. Reports and
  emergency meetings (Hub only, once per player) open a 45-second vote. Living players vote
  for someone or **Skip**; a tied vote or a skip ejects nobody.
- **Ejections and endings** — ejecting the saboteur gives the crew the win. Ejecting a
  crewmate continues the game unless the saboteur now equals the living crew (parity). A
  saboteur who leaves or disconnects also hands the crew the win; a crewmate who leaves has
  their unfinished tasks removed. Dead crew become ghosts: they can still move and finish
  tasks, but cannot report, call meetings or vote.
- **After the match** — **New round** returns everyone to the lobby with the same players.

The host keeps the authoritative game state. Guests receive a snapshot addressed to their
own player id, so roles, tasks and unreported deaths are never sent to the wrong peer.
Older app versions simply ignore these game frames.

## Using the app

1. **Pair the two PCs** — in Windows Settings → Bluetooth, or in the app press
   **Scan Devices**, select the other PC and press **Pair Selected** (confirm the code on
   both machines). Make sure the other PC is discoverable if it does not appear.
2. Start the app on both PCs. The **Nickname** box is pre-filled with the computer name;
   edit it and press Enter to broadcast the change.
3. On PC **A**, press **Listen**. The status pill shows the listening state. Auto-listen
   can be left enabled so the app is ready as soon as it starts.
4. On PC **B**, press **Scan Devices**, select PC **A**, and press **Connect** (or enter its
   MAC address). Both sides now show each other in the channel list and public room.
5. Chat in **Public Room**, start a private channel by selecting a peer, drop files on the
   composer, or open **Games** for Chess, Caro, Tag or Sabotage.
6. No second PC? Press **Add Demo Peer** to chat, transfer files and play games against a
   local bot.

The top bar also contains **Help** (in-app connection steps), the **EN / VI** language toggle
and a **sound** toggle. Preferences are saved to `%LocalAppData%\BluetoothChat\settings.json`.

**Scan Devices** now lists both paired devices and nearby discoverable classic-Bluetooth
devices. On the other PC, turn on discoverability in Windows Settings → Bluetooth & devices →
Advanced while pairing. If a connection still fails, `%LocalAppData%\BluetoothChat\diagnostics.log`
records the scan, pairing and RFCOMM channel results for troubleshooting.

## Build from source

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet build -c Release
dotnet run -c Release
```

Packages used: `InTheHand.Net.Bluetooth` 4.1.40 (Bluetooth types) and `Newtonsoft.Json`
13.0.3 (one-line JSON frame headers). The RFCOMM transport talks to Winsock directly
(`AF_BTH` / `BTPROTO_RFCOMM`).

### Single-file publish (self-contained, no .NET needed)

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true
```

The result is `bin\Release\net8.0-windows\win-x64\publish\BluetoothChat.exe`, which can be
renamed to `BluetoothChat-1.11-win-x64.exe` and copied to any Windows 10/11 x64 PC. Upload it
to a GitHub release with a matching version tag (for example `v1.11`): the auto-updater compares
that tag with the app version, downloads the `*-win-x64.exe` asset and verifies its SHA-256
digest (the GitHub asset `digest`, or a `SHA256: <hex>` line in the release notes).

### MSI installer

An MSI is not required for normal use because the exe is already self-contained. If you
prefer an installer, wrap the published folder with WiX Toolset v4 (`wix build`) or Inno
Setup using the exe as the only payload.

## Protocol notes

- One-line JSON frames over RFCOMM; the public room uses `scope=PUBLIC`, private, typing and
  game messages use `scope=PRIVATE` with the target peer id.
- Capabilities are advertised in `HELLO` / `NICK` (`typing,games,sabotage` since v1.7). The game
  room filters opponents by capability: Sabotage needs `sabotage`, the board games need
  `games`. Unknown fields and unknown frame types are ignored by older versions.
- File bodies are streamed as 32 KB chunks after the `FILE` header; transfers are verified by
  size and reported with `FILE_UPDATE` states.
- `GAME` frames carry a compact JSON payload (`action`, `game`, `from`, `move`, `note`,
  `data`) and are validated and size-limited on receipt. Sabotage uses `sab-state` (host to
  guest snapshot), `sab-act` (guest action) and `sab-end` (host closed the table/full lobby)
  actions, with `data` capped at 3900 characters.

## License

MIT — see the repository license.
