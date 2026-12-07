# VRC-OSC-Handy

> A Windows desktop companion app that bridges **Spotify**, **VoiceMeeter**, and **Whisper Speech-to-Text** directly into VRChat via the OSC protocol.

[![Platform](https://img.shields.io/badge/platform-Windows-blue?logo=windows)](https://github.com/dragon99z/VRC-OSC-Handy)
[![Framework](https://img.shields.io/badge/.NET-10%20LTS-purple)](https://dotnet.microsoft.com/)
[![Language](https://img.shields.io/badge/language-C%23-green?logo=csharp)](https://github.com/dragon99z/VRC-OSC-Handy)
[![License](https://img.shields.io/github/license/dragon99z/VRC-OSC-Handy)](https://github.com/dragon99z/VRC-OSC-Handy)
[![DeepWiki](https://img.shields.io/badge/docs-DeepWiki-orange)](https://deepwiki.com/dragon99z/VRC-OSC-Handy)

![VRC-OSC-Handy main window](docs/screenshot.png)

---

## Overview

**VRC-OSC-Handy** is a Windows WPF application designed to enhance the VRChat experience by connecting external services to the game via **Open Sound Control (OSC)**. It acts as a central hub where multiple background services feed real-time data into a unified OSC engine, letting you:

- 🎵 Display your currently playing Spotify track (with a live progress bar) in the VRChat chatbox
- 🎛️ Control VoiceMeeter gains, mutes, and bus assignments directly from the companion UI
- 🎤 Transcribe your microphone speech using Whisper AI and inject it into the VRChat chatbox in real-time

---

## Features

### 🎵 Spotify Integration
- OAuth2 login in your default browser; the login is remembered, so later starts connect without a browser
- High-frequency polling of the Spotify playback API to keep the chatbox progress bar in sync
- Formats track name, artist, and progress information for the VRChat chatbox display

### 🎛️ VoiceMeeter Integration
- Uses a small native VoiceMeeter Remote API wrapper to dynamically generate UI controls in the main window
- Supports gain sliders, mute toggles, and bus assignments
- Polls VoiceMeeter for "dirty" parameter changes to reflect hardware state in the UI without manual refresh

### 🎤 Speech-to-Text (STT) Integration
- Powered by `Whisper.net` with GGML model support
- Captures microphone audio at 16 kHz via `NAudio`
- Runs on the GPU (CUDA for NVIDIA, Vulkan for AMD/Intel/older NVIDIA) or the CPU, picked in the **Runs on** dropdown
- Downloads the chosen Whisper model automatically on first start
- Transcribed text is automatically injected into the VRChat chatbox via the OSC engine

### ⚙️ OSC Engine
- Built on `BuildSoft.OscCore` and `VRCOscLib`
- Transmits UDP packets to VRChat's OSC endpoint
- Supports custom VRChat avatar parameter mappings via `vrc_config.json`
- Ready-made avatar phone (`OscHandy.unitypackage`) whose screen controls everything above — see [Avatar Setup](#avatar-setup-osc-handy-phone)

### 🖥️ App
- ⚙ Settings window: automatic updates and background particles on/off
- Setup installs update themselves: at startup the app offers the latest GitHub release and installs it silently
- Keyboard and screen-reader friendly: every control has an accessible name, Tab shows a focus outline, and Menu key / Shift+F10 opens the parameter editor like a right-click

---

## Requirements

| Requirement | Details |
|---|---|
| **OS** | Windows 10 / 11 (64-bit recommended) |
| **.NET** | [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) to run; .NET 10 SDK to build |
| **Build Tool** | Visual Studio 2026 (only to build from source) |
| **Architecture** | `x64` required for the native Whisper/VoiceMeeter components |
| **VRChat** | OSC must be enabled in VRChat settings |
| **VoiceMeeter** | Optional — only required for audio control features |
| **Spotify Account** | Required for Spotify integration |
| **GPU** | Optional — NVIDIA (CUDA 13) or any Vulkan-capable card speeds up Whisper |

---

## Installation

Download one of these from the [latest release](https://github.com/dragon99z/VRC-OSC-Handy/releases/latest):

| File | What it is |
|---|---|
| `VRC-OSC-Handy-Setup.exe` | Full installer. Installs for your user (`%LOCALAPPDATA%\Programs`) or, as admin, for all users; shortcuts are optional |
| `VRC-OSC-Handy-WebSetup.exe` | Small installer that downloads the latest app while installing |
| `VRC-OSC-Handy-win-x64.zip` | Portable: unzip anywhere and run `VRC-OSC-Handy.exe` |

Installs made with either setup check for a new release at startup, ask, and update themselves (turn this off in the ⚙ Settings window). The zip doesn't update itself.

---

## Building from Source

### 1. Clone the Repository

```bash
git clone https://github.com/dragon99z/VRC-OSC-Handy.git
cd VRC-OSC-Handy
```

### 2. Open in Visual Studio

Open `VRC-OSC-Handy.sln` in **Visual Studio 2026**.

### 3. Restore NuGet Packages

Restore the SDK-style NuGet dependencies. In Visual Studio use **Restore NuGet Packages**, or run `dotnet restore VRC-OSC-Handy.sln` from a Windows terminal.

### 4. Set Build Configuration

Set the build configuration to **Release** and the platform to **x64** for full compatibility with native dependencies (Whisper.net CUDA).

### 5. Build and Run

Build the solution and run the executable. On first launch, the application will automatically create the required configuration files in your AppData directory.

For command-line builds on Windows: `dotnet build VRC-OSC-Handy.sln -c Release -p:Platform=x64`.

A small xunit test project (`VRC-OSC-Handy.Tests/`) covering pure helper
logic is included in the solution: `dotnet test VRC-OSC-Handy.sln -p:Platform=x64`.

---

## Configuration

VRC-OSC-Handy stores its configuration in `%AppData%\VRC Handy\`. Two JSON
files control its behaviour. (Whisper models go to `models\` and logs to
`Logs\log_<date>.txt`, both next to the executable.)
Both are normally edited through the app's own UI (the Settings panel), which
writes the files back out for you — you don't need to hand-edit them, though
you can since they're plain JSON.

### `config.json` — Application Settings

Stores Spotify credentials, Whisper STT preferences and general app settings:

```json
{
  "SpotifyConfig": {
    "Enabled": false,
    "ClientID": "your-client-id",
    "ClientSecret": "your-client-secret"
  },
  "STT": {
    "Model": 0,
    "Language": 0,
    "Translate": false,
    "Runtime": ""
  },
  "General": {
    "AutoUpdate": true,
    "Particles": true
  }
}
```

| Key | Description |
|---|---|
| `SpotifyConfig.Enabled` | Whether Spotify integration is turned on |
| `SpotifyConfig.ClientID` / `ClientSecret` | Your Spotify Developer App credentials — set these from the Settings panel in the app, which unmasks/masks the fields and saves them for you |
| `STT.Model` | Index into the app's Whisper model dropdown (built from the Whisper.net `GgmlType` list — tiny/base/small/medium/large variants); pick it from the UI rather than guessing the index |
| `STT.Language` | Index into the app's language dropdown (`auto`, `en`, `zh`, `de`, `es`, `ru`, `ko`, `fr`, `ja`, `pt`, `tr`, `pl`, `ca`, `nl`, and more) |
| `STT.Translate` | Whether Whisper translates non-English speech to English instead of transcribing it as-is |
| `STT.Runtime` | Engine chosen in the STT panel's **Runs on** dropdown (CUDA, Vulkan or CPU); empty means the best one this PC supports |
| `General.AutoUpdate` | Check GitHub for a new release at startup and offer to install it (only for installs made with the setup) — toggle it in the ⚙ Settings window |
| `General.Particles` | Show the animated background particles; turning it off also stops their per-frame work — toggle it in the ⚙ Settings window |

On first launch the app copies these defaults out of its embedded resources;
on every later launch it additively merges in any new keys the bundled
defaults have gained, without touching or removing values you've already set.

### `vrc_config.json` — VRChat OSC Parameter Mapping

Maps the app's Spotify/VoiceMeeter/OSC state to VRChat avatar parameter and
chatbox paths. The real schema has a `Spotify` section, an `Other` section
(clock + STT chatbox toggles), and five `Strip0`–`Strip4` sections — one per
VoiceMeeter strip, each with the same set of bus/mute/gain parameters:

```json
{
  "Spotify": {
    "Next": "Handy/Spotify/Next",
    "Last": "Handy/Spotify/Last",
    "PlayPause": "Handy/Spotify/PlayPause",
    "Song": "Handy/Spotify/Song",
    "ProgressBar": "Handy/Spotify/ProgressBar"
  },
  "Other": {
    "Time": "Handy/Other/Time",
    "STT": "Handy/Other/STT"
  },
  "Strip0": {
    "A1": "Handy/Strip0/A1",
    "A2": "Handy/Strip0/A2",
    "A3": "Handy/Strip0/A3",
    "A4": "Handy/Strip0/A4",
    "A5": "Handy/Strip0/A5",
    "B1": "Handy/Strip0/B1",
    "B2": "Handy/Strip0/B2",
    "B3": "Handy/Strip0/B3",
    "Mute": "Handy/Strip0/Mute",
    "Gain": "Handy/Strip0/Gain"
  }
}
```

`Strip1` through `Strip4` repeat the same `A1`–`A5`/`B1`–`B3`/`Mute`/`Gain`
shape. The `Strip0..Strip4` split mirrors VoiceMeeter's fixed 5-strip layout
and is baked into the app's config classes, so it isn't a flexible list —
rename the target avatar-parameter paths, but don't restructure the strips.

---

## Dependencies

| Package | Purpose |
|---|---|
| [`NAudio`](https://github.com/naudio/NAudio) ([NuGet](https://www.nuget.org/packages/NAudio)) | Microphone audio capture at 16 kHz |
| [`Whisper.net`](https://github.com/sandrohanea/whisper.net) ([NuGet](https://www.nuget.org/packages/Whisper.net)) | AI-powered speech-to-text (GGML models) |
| [`Whisper.net.Runtime`](https://www.nuget.org/packages/Whisper.net.Runtime) / [`.Cuda.Windows`](https://www.nuget.org/packages/Whisper.net.Runtime.Cuda.Windows) / [`.Vulkan`](https://www.nuget.org/packages/Whisper.net.Runtime.Vulkan) | CPU, CUDA and Vulkan engines for Whisper |
| [`SpotifyAPI.Web`](https://www.nuget.org/packages/SpotifyAPI.Web) / [`.Auth`](https://www.nuget.org/packages/SpotifyAPI.Web.Auth) ([GitHub](https://github.com/JohnnyCrazy/SpotifyAPI-NET)) | Spotify playback data polling and the OAuth2 login callback server |
| [`EmbedIO`](https://github.com/unosquare/embedio) ([NuGet](https://www.nuget.org/packages/EmbedIO)) | Local web server for the Spotify login callback |
| [`BuildSoft.OscCore`](https://github.com/Builder-Soft/OscCore) ([NuGet](https://www.nuget.org/packages/BuildSoft.OscCore)) | OSC packet encoding |
| [`VRCOscLib`](https://github.com/ChanyaVRC/VRCOscLib) ([NuGet](https://www.nuget.org/packages/VRCOscLib)) | VRChat-specific OSC abstractions |
| [`Newtonsoft.Json`](https://www.newtonsoft.com/json) ([NuGet](https://www.nuget.org/packages/Newtonsoft.Json)) | Config file (de)serialization |
| [VoiceMeeter](https://vb-audio.com/Voicemeeter/) (optional) | Installed separately; the in-tree wrapper calls its Remote API DLL |
| [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) | Runs the app |
| [Inno Setup 6](https://jrsoftware.org/isinfo.php) (build only) | Builds the installer |

The avatar phone needs the Unity packages listed under [Avatar Setup](#requirements-1).

Native dependencies are supplied through NuGet/runtime assets and the application targets Windows x64. `dotnet publish` (and the release zips) keep only `VRC-OSC-Handy.exe` and its own files in the main folder and move every library into `lib\`; `LibFolder.cs` tells .NET to load them from there.

Speech-to-text can run on the GPU. Pick the engine in the STT panel's **Runs on** dropdown, which only lists what your PC supports:
- **GPU (CUDA)** for NVIDIA cards, needs the [NVIDIA CUDA Toolkit 13](https://developer.nvidia.com/cuda-downloads) (a **Get CUDA** button appears if it is missing).
- **GPU (Vulkan)** for AMD, Intel and older NVIDIA cards, works with the normal graphics driver.
- **CPU** everywhere, slowest.

---

## Architecture

The application is structured around a central `MainWindow` orchestration layer that manages the lifecycle of all integrations and synchronises data across threads.

```
┌─────────────────────────────────────────────────────┐
│                    MainWindow                        │
│          (Thread-safe UI dispatcher hub)             │
└────────┬────────────┬──────────────┬────────────────┘
         │            │              │
   ┌─────▼──────┐ ┌───▼────────┐ ┌──▼────────────┐
   │  Spotify   │ │VoiceMeeter │ │  STT (Whisper) │
   │  Module    │ │  Module    │ │    Module      │
   └─────┬──────┘ └───┬────────┘ └──┬────────────┘
         │            │              │
         └────────────▼──────────────┘
                 ┌────────────┐
                 │ VRCOSC     │
                 │ OSC Engine │
                 └─────┬──────┘
                       │ UDP
                 ┌─────▼──────┐
                 │  VRChat    │
                 └────────────┘
```

For a full technical deep-dive into each subsystem, see the [DeepWiki documentation](https://deepwiki.com/dragon99z/VRC-OSC-Handy).

`MainWindow`'s C# is split across several `MainWindow.*.cs` partial-class
files by responsibility (config I/O, the VoiceMeeter panel, the parameter
editor popup, Spotify settings, STT settings) rather than one large file —
see `CLAUDE.md`'s Architecture section for exactly what lives where.

| Wiki Page | Description |
|---|---|
| [Overview](https://deepwiki.com/dragon99z/VRC-OSC-Handy/1-overview) | High-level architecture and component relationships |
| [Getting Started & Setup](https://deepwiki.com/dragon99z/VRC-OSC-Handy/1.1-getting-started-and-setup) | Build environment, NuGet packages, and project structure |
| [Application Lifecycle & Bootstrap](https://deepwiki.com/dragon99z/VRC-OSC-Handy/1.2-application-lifecycle-and-bootstrap) | App startup, CrashHandler, and MainWindow initialisation |
| [Core Architecture](https://deepwiki.com/dragon99z/VRC-OSC-Handy/2-core-architecture) | MainWindow as integration hub and OSC UDP packet transmission |
| [Configuration System](https://deepwiki.com/dragon99z/VRC-OSC-Handy/3-configuration-system) | `config.json` and `vrc_config.json` deep dive |
| [Spotify Integration](https://deepwiki.com/dragon99z/VRC-OSC-Handy/4-spotify-integration) | OAuth2 flow and playback polling loops |
| [VoiceMeeter Integration](https://deepwiki.com/dragon99z/VRC-OSC-Handy/5-voicemeeter-integration) | RemoteControle wrapper and dirty-parameter polling |
| [Speech-to-Text Integration](https://deepwiki.com/dragon99z/VRC-OSC-Handy/6-speech-to-text-(stt)-integration) | Whisper.net pipeline, GGML models, and async audio capture |
| [Infrastructure & Utilities](https://deepwiki.com/dragon99z/VRC-OSC-Handy/7-infrastructure-and-utilities) | DebugLogger, CrashHandler, and ParticleSystem UI |
| [Glossary](https://deepwiki.com/dragon99z/VRC-OSC-Handy/8-glossary) | Key terms and definitions |

---

## VRChat OSC Setup

1. Launch VRChat and open **Action Menu → Options → OSC → Enabled**.
2. Start VRC-OSC-Handy — it will automatically connect to VRChat's OSC endpoint (default port `9000`).

> **Tip:** If you use a custom avatar with specific parameters, configure `vrc_config.json` to map those parameters to the application's functions.

---

## Avatar Setup (OSC Handy phone)

`OscHandy.unitypackage` adds a phone to your avatar. You hold it in one hand and tap its touchscreen with the index finger of the other. Its pages show and control Spotify, VoiceMeeter, the clock and speech-to-text through this app. Full details are in [`OscHandy-setup.md`](OscHandy-setup.md).

### Requirements

Install these through the VRChat Creator Companion (VCC) or ALCOM before importing the package (the versions it was built with; newer should work):

| Package | Version |
|---|---|
| [VRChat SDK - Avatars](https://vrchat.com/download/sdk3-avatars) (`com.vrchat.avatars`) | 3.10.6 |
| [VRCFury](https://vrcfury.com/) (`com.vrcfury.vrcfury`) | 1.1529.0 |
| [Modular Avatar](https://modular-avatar.nadena.dev/) (`nadena.dev.modular-avatar`) | 1.19.2 (1.19.0 minimum) |
| [NDMF](https://ndmf.nadena.dev/) (`nadena.dev.ndmf`) | 1.15.1 (installed with Modular Avatar) |
| [lilToon](https://lilxyzw.github.io/lilToon/) (`jp.lilxyzw.liltoon`) | 2.4.1 |

Get them with the [VRChat Creator Companion](https://vcc.docs.vrchat.com/) or [ALCOM](https://vrc-get.anatawa12.com/alcom/).

You also need [Unity 2022.3.22f1](https://unity.com/releases/editor/archive) and a **humanoid** avatar (the phone anchors to the Humanoid Left Hand and Right Hand bones).

### Install

1. Import `OscHandy.unitypackage` (everything lands in `Assets/Osc Handy/`).
2. Click **Tools → OSC Handy → Editor**.
3. Select your avatar in the Hierarchy (the object with the VRC Avatar Descriptor). The window's **Avatar** field follows your selection. You can skip this if the scene has only one avatar.
4. Click **Add to avatar**.
5. Upload the avatar.

The window checks that VRCFury and Modular Avatar are installed and the avatar is humanoid, adds `OscHandy.prefab` under the avatar root, places the phone in each palm and scales it to the hand size. Pressing the button again on the same avatar refits the grip instead of adding a second phone. To remove the phone, press Ctrl+Z right after adding it or delete the `OscHandy` object.

You don't need to edit your FX layer, menu or parameters: VRCFury, Modular Avatar and the OSC Handy build plugin merge everything at upload. The prefab's FX and Gesture layers are added, a `OscHandy/Layout` FX layer places the touch areas under the tiles, the **Phone** menu appears under `Addons`, and every `Handy/*` parameter keeps its original name so this app can reach it.

The phone uses the default parameter paths from `vrc_config.json`. If you rename a path in the app, the phone's control for it stops working.

### Customise

The settings sit on the `OscHandyConfig` component of the `OscHandy` object (one per avatar) and are edited in **Tools → OSC Handy → Editor**:

- **Layout**: drag the tiles of each screen (optional snap to grid), right-click a tile to hide, reset or remove it, add your own pictures, or set an own 512 x 1064 background.
- **Look**: body colour and a Plastic, Metallic or Glass finish.
- **Settings**: switch off Spotify, Voicemeeter, Time or speech to text, pick your Voicemeeter edition (Normal 2 strips, Banana 3, Potato 5) and type your own strip names.

See [`OscHandy-setup.md`](OscHandy-setup.md) for every option.

### Use

Open the Action Menu → **Addons → Phone**:

- **Phone** shows the phone in your hand; **Left Hand** switches it to your left hand (off = right hand).
- **Spotify / Voicemeeter / Other** submenus work the same controls as the screen.
- On the screen, the home tiles open the Spotify, Voicemeeter (strips 0–4), Time and STT pages. **Back** and **Home** navigate; on a strip page, drag along the slider to change the gain. Lamps and gain bars show the state this app sends back.

### Parameter cost

Only 2 synced bits (`OscHandy/On`, `OscHandy/Left`), so others see the phone and which hand holds it. The touch receivers and all `Handy/*` OSC parameters are local only, so only you see the screen.

To fine-tune the hold, move `OffsetR`/`OffsetL` (under `AnchorR`/`AnchorL`), or change the scale of `Phone` to resize it. **Fit grip to hands again** overwrites these changes.

---

## Enabling Spotify

1. Go to the [Spotify Developer Dashboard](https://developer.spotify.com/dashboard) and create a new application.
2. Set the redirect URI to exactly `http://127.0.0.1:5656/callback` — the app's embedded auth server is hard-coded to that address and port, so it must match. (Spotify rejects `localhost` redirect URIs as insecure; use the IP literal.)
3. In VRC-OSC-Handy's Settings panel, enter your **Client ID** and **Client Secret** (this saves them into `config.json` for you).
4. Click **Connect Spotify** — the Spotify login opens in your default browser. After you allow access, the app connects and remembers the login (`%AppData%\VRC Handy\spotify_token.json`), so the next start connects without opening the browser.

---

## Speech-to-Text Models

VRC-OSC-Handy uses [Whisper.net](https://github.com/sandrohanea/whisper.net) with GGML models. Pick one in the STT panel; models not on disk yet are marked "(downloadable)" and are downloaded into `models\` next to the executable the first time you start STT with them.

| Model | Size | Speed | Accuracy |
|---|---|---|---|
| `tiny` | ~75 MB | ⚡⚡⚡ | ★★☆☆☆ |
| `base` | ~142 MB | ⚡⚡ | ★★★☆☆ |
| `small` | ~466 MB | ⚡ | ★★★★☆ |
| `medium` | ~1.5 GB | 🐢 | ★★★★★ |
| `large` (v1–v3, v3-turbo) | ~1.6–3 GB | 🐢🐢 | ★★★★★ |

Where it runs is set by the **Runs on** dropdown (see [Dependencies](#dependencies)); after STT has started once, switching it needs an app restart.

---

## Contributing

Contributions, bug reports, and feature requests are welcome! Please open an [issue](https://github.com/dragon99z/VRC-OSC-Handy/issues) or submit a pull request.

1. Fork the repository
2. Create your feature branch (`git checkout -b feature/my-feature`)
3. Commit your changes (`git commit -m 'Add my feature'`)
4. Push to the branch (`git push origin feature/my-feature`)
5. Open a Pull Request

For architecture notes, build caveats, and rules for AI coding agents working
in this repo, see [`CLAUDE.md`](CLAUDE.md) and [`AGENTS.md`](AGENTS.md).

### VoiceMeeter is optional

VoiceMeeter really is optional, as described above: if it isn't installed,
`MainWindow` catches the startup failure, leaves the VoiceMeeter panel
showing "Voicemeeter not found!", and the rest of the app (Spotify, Whisper
STT, OSC) runs normally. See `CLAUDE.md`'s Architecture section for exactly
which call sites are null-guarded.

---

## Documentation

Full technical documentation is available on **DeepWiki**:
👉 [![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/dragon99z/VRC-OSC-Handy)

---

## Acknowledgements

- [Whisper.net](https://github.com/sandrohanea/whisper.net) — .NET bindings for OpenAI Whisper
- [SpotifyAPI-NET](https://github.com/JohnnyCrazy/SpotifyAPI-NET) — Spotify Web API wrapper
- [VRCOscLib](https://github.com/ChanyaVRC/VRCOscLib) — VRChat OSC library
- [NAudio](https://github.com/naudio/NAudio) — .NET audio library
- [BuildSoft.OscCore](https://github.com/Builder-Soft/OscCore) — OSC library
- [EmbedIO](https://github.com/unosquare/embedio) — embedded web server
- [Newtonsoft.Json](https://www.newtonsoft.com/json) — JSON framework
- VoiceMeeter by [VB-Audio](https://vb-audio.com/Voicemeeter/)

Avatar phone (`OscHandy.unitypackage`):

- [VRChat SDK - Avatars](https://vrchat.com/download/sdk3-avatars) — avatar SDK
- [VRCFury](https://vrcfury.com/) ([GitHub](https://github.com/VRCFury/VRCFury)) — prefab and controller merging
- [Modular Avatar](https://modular-avatar.nadena.dev/) ([GitHub](https://github.com/bdunderscore/modular-avatar)) and [NDMF](https://ndmf.nadena.dev/) ([GitHub](https://github.com/bdunderscore/ndmf)) by bd_ — non-destructive avatar tooling
- [lilToon](https://lilxyzw.github.io/lilToon/) ([GitHub](https://github.com/lilxyzw/lilToon)) by lilxyzw — toon shader
- [VRChat Creator Companion](https://vcc.docs.vrchat.com/) and [ALCOM](https://vrc-get.anatawa12.com/alcom/) — package managers
