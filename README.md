# Bluetooth Chat 1.6

A Windows desktop chat, file-transfer and mini-game app that runs entirely over **classic
Bluetooth RFCOMM** — no Wi-Fi, router or internet connection is needed for chatting, files or
games. Two PCs (or one PC with the built-in **Demo Peer**) can chat in a public room, open
private 1-on-1 chats, send files up to 10 MB, and play **Chess**, **Caro** (Gomoku) and
**Tag** (Chase) against each other.

Built with C# / WinForms on **.NET 8**. Ships as a single, self-contained `BluetoothChat.exe`
for Windows 10/11 x64, so no runtime or installer is required. New in 1.6: the app updates
itself from GitHub Releases when online.

## Download and run

1. Download `BluetoothChat-1.6-win-x64.exe` from
   [Releases](https://github.com/theguy1809/chat-bluetooth/releases/latest).
2. Double-click it. The first launch may ask for the usual Windows SmartScreen confirmation
   because the exe is not code-signed.
3. Pair the two PCs once through Windows Bluetooth settings (or use **Scan Devices** →
   **Pair Selected** inside the app), then start the app on both machines.

No admin rights, no .NET installation and no network access are required for Bluetooth chat.

## Auto-update (new in 1.6)

- About two seconds after launch the app quietly asks GitHub for the latest release. When
  Bluetooth chat is needed offline, the failed check is ignored silently.
- If a newer version exists, the single-file exe is downloaded in the background to
  `%LocalAppData%\BluetoothChat\updates`. The download is verified against the release's
  SHA-256 digest before it is ever used.
- The version label at the bottom-right of the top bar changes to **Update vX.Y**. Click it,
  confirm the restart, and the app swaps its own exe with the verified download and reopens
  as the new version. Declining keeps the download ready for the next click.
- Clicking the version label at any time checks for updates immediately and reports the
  result in the status bar. A running app re-checks every 6 hours.
- If the install folder is read-only (for example `Program Files`), the updated copy is
  launched from `%LocalAppData%\BluetoothChat\updates` instead.
- Disable the automatic check with `--no-update` or the environment variable
  `BLUETOOTHCHAT_NO_UPDATE=1`. The update check needs internet access to GitHub; chat, file
  transfer and games never do. `BLUETOOTHCHAT_UPDATE_URL` can point the updater at a mirror
  serving the same GitHub release JSON format.

## Features

- **Public room and private chats** — listen and connect at the same time (mesh), up to
  8 peers, with unread badges and per-peer private channels.
- **File transfer** — drag and drop files up to 10 MB; chunked at 32 KB with progress,
  delivery states, and one-click Retry on a failed card.
- **Typing indicators** — shown only to peers that advertise the `typing` capability.
- **Rich, dark interface** — custom-drawn transcript with emoji picker, link detection,
  file preview cards, high-DPI support and a single-file build.
- **English / Tiếng Việt** — live language toggle in the top bar; remembers your choice.
- **Demo Peer** — a local loopback peer for testing chat, typing, files and all three games
  on a single PC.
- **Games over Bluetooth** — play right inside the app over the same paired RFCOMM link,
  with no Wi-Fi or internet involved.
- **Auto-update** — checks GitHub Releases on startup, downloads and verifies the new exe
  in the background, and installs it after one confirmed restart.

## Games (new in 1.5)

Click **Games** in the top bar. Choose a tab, pick an opponent (a connected peer or
**Demo Peer**), then click **Invite to play**. The host is player 1 and moves first; the
guest is player 2. Moves are made by clicking a piece and then a highlighted destination.
Use **Resign** to concede (with confirmation) and **Rematch** for another round. Closing
the game window during a live match resigns it.

| Game | Board | Rules |
|---|---|---|
| **Chess** | 8×8 | Full legal moves: castling, en passant, promotion (auto-queen when a pawn reaches the last rank), check, checkmate, stalemate and K+N vs K insufficient-material draw. Host plays White; guest plays Black. |
| **Caro** | 15×15 | Five or more stones in a row (horizontal, vertical or diagonal) wins. Host plays X; guest plays O. |
| **Tag (Chase)** | 9×9 | Four wall blocks. The red chaser (host) starts bottom-centre and moves first; the runner (guest) starts top-centre and cannot step onto the chaser. The chaser wins by landing on the runner; the runner wins by surviving 15 moves. |

All three games run peer-to-peer over the Bluetooth link: each move is a private `GAME`
frame addressed to the opponent. The **Demo Peer** plays back automatically (a simple
built-in bot) so you can try every game on one computer. Game frames never appear in chat.

Compatibility: v1.5 advertises a `games` capability in its handshake. Older v1.3/v1.4
peers still chat and share files normally; inviting one to a game shows a polite
"peer needs a newer version" message, and older peers safely ignore the new frame type.

## Using the app

1. **Pair the two PCs** — in Windows Settings → Bluetooth, or in the app press
   **Scan Devices**, select the other PC and press **Pair Selected** (confirm the code on
   both machines). Make sure the other PC is discoverable if it does not appear.
2. Start the app on both PCs. The **Nickname** box is pre-filled with the computer name;
   edit it and press Enter to broadcast the change.
3. On PC **A**, press **Listen**. The health pill shows the listening state. Auto-listen
   can be left enabled so the app is ready as soon as it starts.
4. On PC **B**, press **Scan Devices**, select PC **A**, and press **Connect** (or enter
   its MAC address). Both sides now show each other in the channel list and public room.
5. Chat in **Public Room**, start a private channel by selecting a peer, drop files on
   the composer, or open **Games** for Chess, Caro or Tag.
6. No second PC? Press **Add Demo Peer** to chat, transfer files and play games against a
   local bot.

The top bar also contains **Help** (in-app connection steps), **EN / VI** language toggle
and a **sound** toggle. Preferences are saved to
`%LocalAppData%\BluetoothChat\settings.json`.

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
renamed to `BluetoothChat-1.6-win-x64.exe` and copied to any Windows 10/11 x64 PC. Upload it
to a GitHub release with a matching version tag (for example `v1.6`): the auto-updater compares
that tag with the app version, downloads the `*-win-x64.exe` asset and verifies its SHA-256
digest (the GitHub asset `digest`, or a `SHA256: <hex>` line in the release notes).

### MSI installer

An MSI is not required for normal use because the exe is already self-contained. If you
prefer an installer, wrap the published folder with WiX Toolset v4 (`wix build`) or Inno
Setup using the exe as the only payload.

## Protocol notes

- One-line JSON frames over RFCOMM; public room uses `scope=PUBLIC`, private/typing/game
  messages use `scope=PRIVATE` with the target peer id.
- Capabilities are advertised in `HELLO` / `NICK` (`typing,games` in v1.5). Unknown fields
  and unknown frame types are ignored by older versions.
- File bodies are streamed as 32 KB chunks after the `FILE` header; transfers are verified
  by size and reported with `FILE_UPDATE` states.
- `GAME` frames carry a compact JSON payload (`action`, `game`, `from`, `move`, `note`)
  and are validated and size-limited on receipt.

## License

MIT — see the repository license.
