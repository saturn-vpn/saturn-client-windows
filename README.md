<p align="center">
  <img src="https://raw.githubusercontent.com/saturn-vpn/.github/main/assets/banners/saturn-client-windows.svg" alt="Saturn for Windows" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/saturn-vpn/saturn-client-windows/actions/workflows/ci.yml"><img src="https://github.com/saturn-vpn/saturn-client-windows/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/saturn-vpn/saturn-client-windows/releases/latest"><img src="https://img.shields.io/github/v/release/saturn-vpn/saturn-client-windows?color=5B8DEF&label=release" alt="Latest Release" /></a>
  <a href="https://saturn-vpn.github.io/clients/windows"><img src="https://img.shields.io/badge/docs-saturn--vpn.github.io-8B5CF6" alt="Docs" /></a>
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4" alt=".NET 10" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-10D99B" alt="MIT License" /></a>
</p>

<p align="center">
  <a href="https://saturn-vpn.github.io/">Website</a> ·
  <a href="https://saturn-vpn.github.io/clients/windows">Docs</a> ·
  <a href="https://github.com/saturn-vpn/saturn-panel">Panel</a> ·
  <a href="https://github.com/saturn-vpn/saturn">Protocol</a> ·
  <a href="https://github.com/saturn-vpn/saturn-client-macos">macOS</a> ·
  <a href="https://github.com/saturn-vpn/saturn-client-android">Android</a> ·
  <a href="https://github.com/saturn-vpn/saturn-client-ios">iOS</a> ·
  <a href="https://github.com/saturn-vpn/saturn-client-shared">Shared Core</a>
</p>

# Saturn for Windows

A modern, minimal open-source VPN client for Windows built with **WPF** and **.NET 10**. Powered by the portable [saturn-client-shared](https://github.com/saturn-vpn/saturn-client-shared) core (`shared/` submodule) and the bundled upstream [Saturn Client](https://github.com/saturn-vpn/saturn) engine 1.0.1 (MIT).

## Features

- **Two connection modes**
  - **Proxy (`Apps & Web`)** — starts a local SOCKS5 listener on the engine while the built-in mixed HTTP/HTTPS + SOCKS5 router enforces routing rules and configures the Windows WinINet system proxy. No administrator rights required.
  - **TUN (`Whole Device`)** — full-device tunnel via Wintun supporting TCP, UDP, and ICMP with split-tunneling exclusions and optional kill switch.
- **SATURN v1 transport**: QUIC/HTTP3 with automatic TCP/TLS HTTP2 fallback, stealth mode, padding, custom SNI, pinned server certificate SHA-256, multiple endpoint addresses, custom DNS upstreams, and HTTPS subscriptions with Basic Auth.
- **One-link onboarding & deep links**: open a panel invite `https://<host>/s/<token>` or `saturn://v1?sub=<encoded share URL>#name` (also `saturn://?…`, static `addr`+`key` links, TOML, subscription JSON, file and clipboard). The profile is added or updated in place, its subscription is refreshed immediately, and one click on the orb connects.
- **Subscription lifecycle**: `401/403/404/410` revokes the link — the profile is kept but Connect is refused; network errors, `5xx` and broken JSON fall back to the last cached subscription with a warning. A successful refresh clears the revoked/error state and applies new address, key, SNI and pin.
- **Rule routing**: ordered rules by domain/subdomain, keyword, regex, IP/CIDR (`geoip:ru`, `geoip:cn`, `geoip:private`), port/range, process name, and TCP/UDP protocol — actions: **VPN**, **direct**, **block**.
- **Security & reliability**: DPAPI secret encryption (`CRYPTPROTECT_UI_FORBIDDEN`), ACL-restricted single-instance named pipe, crash recovery, auto-reconnect, auto-connect server selector, kill switch, rotating logs, system tray with cancel/disconnect support, and dark/light/system themes.

## Screenshots

| Home | Connected | Light theme |
| --- | --- | --- |
| ![Saturn for Windows dark theme](docs/screenshot-dark.png) | ![Saturn for Windows connected over QUIC](docs/screenshot-connected.png) | ![Saturn for Windows light theme](docs/screenshot-light.png) |

| Servers | Routing | Logs |
| --- | --- | --- |
| ![Saturn for Windows servers](docs/screenshot-servers.png) | ![Saturn for Windows routing rules](docs/screenshot-routing.png) | ![Saturn for Windows logs](docs/screenshot-logs.png) |

## Installation

Download **`saturn-client-windows-win-x64-setup.exe`** (recommended) or the portable `saturn-client-windows-win-x64.zip` from [Releases](https://github.com/saturn-vpn/saturn-client-windows/releases/latest) and verify its SHA-256 against `SHA256SUMS.txt`.

**Installer:** run `saturn-client-windows-win-x64-setup.exe`. It installs Saturn per-user (no administrator rights required), creates Start Menu and optional Desktop shortcuts, registers the `saturn://` protocol handler, and adds an uninstaller in **Settings → Apps**. Current builds are unsigned, so Windows SmartScreen may show a warning — choose **More info → Run anyway**.

**Portable ZIP:** extract the entire archive to a writable folder (do not run from inside the zip) and run `Saturn.exe`.

1. Open the invite link sent by your administrator (`https://<host>/s/<token>` or `saturn://v1?sub=…`). Windows hands `saturn://` links to Saturn through `"Saturn.exe" --import "%1"`; the same flow accepts a pasted share URL or link on the Home/Servers screen. A non-blocking banner confirms the profile is added/updated and its subscription is loaded.
2. Click the orb to connect. **TUN** mode requests UAC elevation and uses the bundled Wintun driver. Re-opening the same invite updates the existing profile (no duplicate); a revoked link is reported clearly instead of connecting.

Manual imports (`Servers → +`: link, file, subscription, manual) still open the import dialog and work as before.

## Build and test

Requirements: Windows 10/11 x64 and .NET 10 SDK.

```powershell
git clone --recursive https://github.com/saturn-vpn/saturn-client-windows.git
cd saturn-client-windows
# if cloned without --recursive:
git submodule update --init --recursive

python shared/scripts/check-ui-contract.py --repo .
dotnet build src\Saturn.App\Saturn.App.csproj -c Release
dotnet build Saturn.slnx -c Release
dotnet test Saturn.slnx -c Release --no-build
```

The shared suite has 122 tests (`dotnet test shared/Saturn.Shared.slnx -c Release`). Windows-specific tests cover DPAPI, WinINet proxy restore, protocol command registration, `SATURN_HOME` data-root resolution and `InviteFlow` import without an engine (13 deterministic tests: `dotnet test Saturn.slnx -c Release --no-build --filter "FullyQualifiedName!~EngineSmokeTests"`). Two `EngineSmokeTests` exercise real bundled `saturn-client.exe` + `saturn-server.exe` traffic when the server binary is available.

Publish a self-contained `win-x64` bundle (uses the engine already present in `third_party\saturn\saturn-client.exe`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

`fetch-engine.ps1` keeps the existing bundled engine by default. With `-Force` it uses a sibling `..\..\saturn\target\release\saturn-client.exe` if present, otherwise downloads `saturn-windows-x86_64-v<tag>.tar.gz` and `SHA256SUMS.txt` from `github.com/saturn-vpn/saturn` releases, verifies SHA-256 and installs `saturn-client.exe`:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\fetch-engine.ps1 -Force -Version 1.0.1
```

## Architecture

- `src/Saturn.App` (`net10.0-windows`) — WPF UI, XAML views, themes, tray service, dialogs, composition root, non-blocking invite status banner.
- `src/Saturn.Platform.Windows` (`net10.0-windows`) — DPAPI, WinINet system proxy, UAC elevation, Registry autostart and `saturn://` protocol handler, Wintun integration, IPv4/IPv6 process resolver, `SATURN_HOME` data root.
- `shared/` (`saturn-client-shared`, `net10.0`) — `Saturn.Core`, `Saturn.Engine`, `Saturn.Routing`, `Saturn.Desktop`, `Saturn.AppLogic` (`ConnectionController`, `InviteFlow`), `Saturn.Presentation`.

Full documentation is available at [https://saturn-vpn.github.io/clients/windows](https://saturn-vpn.github.io/clients/windows).

## Configuration storage

Data is stored under `%LocalAppData%\Saturn`. Override the root with `SATURN_HOME` (for example, a portable or test directory); isolate the single-instance mutex/pipe with `SATURN_INSTANCE`. Legacy `STUI_*` variables are no longer used:

- `settings.json` — application preferences;
- `profiles.json` — server profiles (secrets encrypted with Windows DPAPI);
- `routing.json` — ordered routing rules;
- `runtime\` — generated engine TOML configs;
- `logs\` — rotating logs;
- `engine\` — downloaded Saturn Client binary.

## Attribution & License

Application source code is licensed under the **MIT License** ([LICENSE](LICENSE)). The bundled **Saturn Client** engine (1.0.1, Saturn VPN Contributors / Saturn) is licensed under the **MIT License**, and **Wintun** uses its WireGuard license. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
