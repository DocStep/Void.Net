# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

Void.Net is a LAN chat application. Every running app is both client and potential host: clients discover a server by UDP broadcast, and a client with hosting enabled starts a server itself if none answers. The shared `Net/` library implements the wire protocol, authentication, and state replication; `WinFormUI/`, `AvaloniaUI/`, and `MAUI/` are three UI front ends over that same library. MAUI is the shipped Windows target (`build-windows.cmd`), WinForms is the older full-featured UI, and Avalonia is an in-progress port.

## Commands

The solution uses the XML format (`VoidNet.slnx`, needs a recent VS 2022 / .NET SDK; this machine has .NET 11.0.100). Projects target net9.0 and net10.0.

```bash
dotnet build VoidNet.slnx                 # all solution projects
dotnet build Net/Net.csproj               # shared protocol library
dotnet build MAUI/MAUI.csproj             # MAUI app (Windows target)
dotnet build WinFormUI/WinFormUI.csproj
dotnet build AvaloniaUI/AvaloniaUI.csproj

dotnet run --project MAUI                 # also WinFormUI / AvaloniaUI
dotnet run --project MAUI -- -console     # runtime switches, see below
dotnet run --project Tests/VideoPlayerTests  # runtime video lifecycle tests (LibVLC)
```

- `build-windows.cmd` publishes the MAUI app: `dotnet publish MAUI/MAUI.csproj -c Release -f net9.0-windows10.0.19041.0 -r win-x64 -p:PublishDir=../Publish`. `Publish/` is gitignored.
- `Tests/VideoPlayerTests` is a console test runner (no xUnit/NUnit) for `AvaloniaUI/VideoPlayer.cs`: it launches each scenario in a child process with an off-screen Avalonia window and checks LibVLC stderr for `get_buffer()`/`no frame!` errors. It takes an optional media path argument, otherwise uses its bundled `h264_720p.mp4` fixture. There is no linter or formatter configured.
- Runtime switches, parsed by `NetConfig.Params` (must be called before constructing `NetClient`): `-console`, `+console`, `-client`, `+client` (`+` variants also log full payloads; `-console`/`-client` allocate a separate Win32 console for the WinExe), `-port <n>`, `-portBroadcaster <n>`. Launch profiles live in `AvaloniaUI/Properties/launchSettings.json` and `MAUI/Properties/launchSettings.json`.
- `MAUI` targets `net9.0-windows10.0.19041.0` but sets `RollForward=Major`, so the framework-dependent build runs on the installed .NET 10/11 runtime. Keep that property unless a .NET 9 runtime is installed; the same applies to output published by `build-windows.cmd`.

## Architecture

### Net library (`Net/`, namespace `VoidNet`)

- `NetMember` is the shared base: `HandleClient` runs the per-connection receive loop, `StreamListenerParser` frames packets, `HandleMessage(tcpClient, PacketTypes, byte[])` is the virtual dispatch point, `SendMessage`/`SendFile` write, `HandleConnectionLost` handles teardown.
- `NetClient` (namespace `VoidNet`) is a process singleton (`NetClient.instance`); its constructor loads `Config` and starts connecting. `NetServer` (namespace `VoidNet.Server`) is the server side. Adding a packet generally means adding a `PacketTypes` value plus a case in both message switches.
- Wire format: `[1-byte PacketTypes][4-byte little-endian length][UTF-8 JSON payload]`, built by `Packet.Build`. `Chat_File` uses a nested container: `[4-byte meta length][Packet_File JSON][4-byte file length][raw bytes]`, built/parsed by `Packet.BuildFile`/`ParseFilePayload`. `PacketTypes` numeric values are part of the wire contract.
- Transport: TCP 7777, UDP broadcast 7778. The client broadcasts `DISCOVER_VOID_SERVER`; the server replies `VOID_SERVER|<machineName>`. If nothing answers and `Config.host` is set, `NetClient.TryConnect` starts `NetServer` and retries indefinitely. Versions must satisfy `NetConfig.versionMin <= version < versionMax` (currently 0.4.0.0 – 0.5.0.0).
- Host failover: the server tells each client its "queue" position (`Sync_Server_Finished`), counting other hostable clients. On connection loss, a client whose queue is within `rehostQueueMax` resets, starts a server, reconnects, and re-logs in (`NetClient.HandleConnectionLost`).
- Auth: PBKDF2-SHA256, 100k iterations, 32-byte salt/hash (`PasswordHasher`); `ClientInfo` holds base64 hash/salt. An unknown login is self-registered through `ChangePassword_Client_Reqiest` (typo is in the enum) when password and new password match. Passwords travel in plain JSON over TCP, and chat text is only XOR-obfuscated with a hard-coded mask (`Crypt`); there is no TLS.
- State replication: the hosting peer is authoritative in memory, but every client persists a local copy. After `Login_Accept` the client sends `Sync_Data` (all known `ClientInfo`s and `Room`s); the server merges by `timestampLastChange` / message `timestamp`, pushes changed rooms to their members and the full room set to the newcomer, then sends `Sync_Server_Finished`. The default room is `Guid.Empty`; direct chats are rooms created by `Room_Create` with the target user's guid.
- Serialization: models are classes with **public fields** annotated `[JsonObject(MemberSerialization.Fields)]`, handled by the `Json` helper (Newtonsoft, `TypeNameHandling.Auto`, `ReferenceLoopHandling.Ignore`). The wire schema is the fields, not properties; renaming a field is a protocol change.
- Persistence (`Dirs`) is relative to `Directory.GetCurrentDirectory()`: `_Data/config.json`, `_Data/style.json`, `_Data/logins.dt` (one JSON `ClientInfo` per line), `_Data/Chats/<roomGuid>/meta.dt`, `_Data/Chats/<roomGuid>/chat.dt` (one JSON message per line), `_Data/Chats/<roomGuid>/Files/`, and `_Data/logs/`. Launch from the directory whose `_Data` you intend to use.
- Logging: `NetMember.Log*` writes colored console output (client `Log` suppressed unless `consoleClient`); `Logger.Log` overwrites `_Data/runtime.info`; `CrashHandlers` appends to `_Data/logs/`. `WinFormUI` has its own duplicate `CrashHandlers.cs` (compiler warning CS0436), so changes to `Net`'s copy do not reach the WinForms app.

### UI integration pattern

- Entry point sequence: `NetConfig.Params(args)` → construct one `NetClient` → subscribe to `de_*` events. UIs reach it through `Program.Client` (WinForms) or `NetClient.instance` (Avalonia/MAUI).
- Callbacks usually fire on socket threads. Marshal to the UI thread in every handler: WinForms checks `InvokeRequired`/`Invoke`, Avalonia uses `Dispatcher.UIThread`, MAUI uses `MainThread.BeginInvokeOnMainThread`.
- UI lists bind directly to the shared observable collections `NetClient.UsersOnline`, `UsersAll`, and `Rooms`. `de_Login_Accepted` is the login → chat transition.
- Each front end has its own theme class writing `_Data/style.json`, and the schemas are incompatible: WinForms `FormStyle` (ForeColor/BackColor/FormBackColor), Avalonia `VoidStyle` (Foreground/Background/Accent/...), MAUI `VoidStyle` (same fields as `FormStyle`). Running different front ends against one `_Data` overwrites the style file.
- `WinFormUI/FormConfig.cs` uses C# 14 `extension` blocks because it targets `net10.0-windows`; `Net` targets `net9.0` (C# 13), so don't use C# 14-only syntax there.

### Repo layout notes

- `VoidNet.slnx` includes only `AvaloniaUI`, `MAUI`, `Net`, `WinFormUI`, `WinLib`, `Tests/VideoPlayerTests`. `UI/`, `UI (Package)/`, and `Win/` contain only leftovers from removed projects; `MAUI/MAUI-example.csproj` is an unused template.
- `Net` depends only on `Newtonsoft.Json`; don't add UI framework dependencies to it.
- `WinLib/` is the Windows dark-title-bar/theme P/Invoke helper used by the desktop UIs. `Net/Lib/libn.cs` also P/Invokes `AllocConsole`. Keep Win32 calls out of cross-platform paths (MAUI targets Android/iOS/MacCatalyst too).
- `src/` contains shared icons and the Inter font consumed by the UI projects. `_Data/` at the repo root is the developer data directory (it contains committed default `config.json` and `style.json`).
- `Void.Net-Obsidian/` is a design-notes vault: `Main.md` tracks known bugs, and `chat-pattern.txt` sketches a password-derived per-chat key scheme that is **not** implemented yet.
- `NetConfig.guid` returns a fresh `Guid` on every access (despite the name); generate and store a `Guid` when stable identity is needed.
