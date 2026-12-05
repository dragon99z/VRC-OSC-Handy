# CLAUDE.md

Guidance for Claude Code (or Claude in general) working in this repository.

## What this is

VRC-OSC-Handy is a Windows WPF (.NET 10) desktop app that bridges Spotify,
VoiceMeeter, and Whisper speech-to-text into VRChat via OSC. The SDK-style app
project (`VRC-OSC-Handy.csproj`) is under `VRC-OSC-Handy/`; a small xunit test
project (`VRC-OSC-Handy.Tests/`) sits alongside it, covering only the pure
helper methods (`VRCOSC.TranslateValue`/`ReverseTranslateValue`/
`GenerateProgressBar`, `MicrophoneCapture.LANGUAGES`/`TO_LANGUAGE_CODE`) — see
"Tests" below. CI is `.github/workflows/build.yml` (see "Tests"). The build/runtime target is Windows x64
because of WPF, VoiceMeeter native API access, and Whisper CUDA
runtimes.

`MainWindow` used to be one ~2800-line `MainWindow.xaml.cs` file; it's now
split by responsibility across several sibling `partial class MainWindow`
files (`MainWindow.ConfigIO.cs`, `MainWindow.VoiceMeeterPanel.cs`,
`MainWindow.ParameterEditor.cs`, `MainWindow.SpotifySettings.cs`,
`MainWindow.SttSettings.cs`) — see "Architecture" below for what lives where.

## Build

- Open `VRC-OSC-Handy.sln` in Visual Studio 2026 with the .NET desktop
  workload, restore NuGet packages, and build the SDK-style project.
- Build config: Release, platform x64 (required for the native
  Whisper/VoiceMeeter components).
- Distributable layout: `dotnet publish VRC-OSC-Handy/VRC-OSC-Handy.csproj
  -c Release -p:Platform=x64 -o publish` leaves only the app's own files in
  the main folder and moves every library into `lib\`
  (`MoveLibrariesToLibFolder` target). `LibFolder.cs` (a module initializer)
  resolves managed and native libraries from `lib\` at runtime; in a plain
  `dotnet build` the libraries stay next to the exe and it does nothing.
  `GenerateDependencyFile` is off because deps.json can't express `lib\`.
- Installer: `installer/VRC-OSC-Handy.iss` (Inno Setup 6) packs `publish\`
  into `installer\Output\VRC-OSC-Handy-Setup.exe`. Per-user install to
  `%LOCALAPPDATA%\Programs` by default, or all users (admin) to Program Files;
  the folder and the Start menu/desktop shortcuts are optional. It gives users write access to
  `models\`/`Logs\` because the app writes them next to its exe. Keep `AppId`
  unchanged. Its version is read from the exe. `/DWeb` (`-DWeb` from Git Bash,
  which mangles `/D`) builds `VRC-OSC-Handy-WebSetup.exe` (~3 MB) from the same
  script: it downloads `releases/latest/download/VRC-OSC-Handy-win-x64.zip` while
  installing (Inno 6.5+ `download extractarchive`, `ArchiveExtraction=full` for
  .zip) and writes the installed exe's version to Add/Remove Programs. That URL is
  why the release zip has no tag in its name; don't add one back.
- Settings: the ⚙ button next to minimize opens `SettingsWindow` (one instance,
  owned by MainWindow, same chrome: drag strip, minimize, close; Escape closes).
  Values are `config.General` (`AutoUpdate`, `Particles`). Particles off
  unsubscribes the per-frame `CompositionTarget.Rendering` work, not just hides it.
  `LimeFocusVisual`, `RoundedButton` and `CustomCheckBox` live in `App.xaml` so both
  windows share them; look them up with `FindResource`, not `Resources[...]`.
  `CustomCheckBox`'s panel needs `Background="Transparent"`: with the checkboxes'
  null background, only the text was clickable.
- Auto update (`Func/AppUpdater.cs`): at startup, only for setup installs
  (`unins000.exe` next to the exe), it reads GitHub's latest release, asks, then
  downloads its `*-Setup.exe`, runs it `/SILENT /UPDATE=1` and closes the app.
  Setup keeps the previous folder and install mode and, because of `/UPDATE=1`,
  starts the app again (`IsAppUpdate` in the .iss). Releases without a setup
  asset are skipped.
- Version: `<Version>` in the `.csproj` (1.0.0 locally); `AssemblyInfo.cs` no
  longer sets one. CI's build job computes the next `vX.Y.Z` tag (runs are
  serialized per branch so two pushes can't get the same one), publishes with
  `-p:Version`, builds the setup, and the release job attaches zip + setup.
- Command-line build is supported by the modern SDK project; on Windows use:
  `dotnet restore VRC-OSC-Handy.sln` and
  `dotnet build VRC-OSC-Handy.sln -c Release -p:Platform=x64`.
- A Linux sandbox still cannot execute or functionally test the Windows app;
  use Windows for the final build/runtime validation.

## Tests

- `VRC-OSC-Handy.Tests/` (xunit) is included in `VRC-OSC-Handy.sln` and builds
  against the same `net10.0-windows`/x64 target as the app (a test project
  can't target a plain non-`-windows` TFM while referencing a
  `net10.0-windows` project). Run it on Windows with `dotnet test
  VRC-OSC-Handy.sln -p:Platform=x64`.
- Coverage is intentionally narrow: `VRCOSCTests.cs` exercises `VRCOSC`'s pure
  math/formatting helpers, and `LanguageMappingTests.cs` checks the
  `MicrophoneCapture.LANGUAGES`/`TO_LANGUAGE_CODE` dictionaries stay
  consistent, `ConfigFileTests.cs` covers the startup config migration
  (`Config/ConfigFile.MergeDefaults`), and `AppUpdaterTests.cs` covers the
  release-tag comparison (`AppUpdater.IsNewer`). Nothing that touches OSC sockets, Spotify, VoiceMeeter, or
  Whisper is under test — those need real hardware/services. Follow this
  pattern (pure-function unit tests only) rather than trying to mock the
  integrations.
- CI: `.github/workflows/build.yml` restores, builds (Release x64), runs
  these tests on `windows-latest` for pushes/PRs to `master`, and uploads
  the built app as an artifact. Each successful push to `master` then
  creates the next `vX.Y.Z` tag (patch + 1, first is `v1.0.0`) and a GitHub
  release with the zipped app and the commit messages since the last tag as
  notes. To bump major/minor, tag the commit itself and push both
  together (`git tag v1.1.0` then `git push --atomic origin master v1.1.0`):
  a version tag on the pushed commit is used as-is. Pushes that change
  nothing under `VRC-OSC-Handy/`, `installer/` or `OscHandy.unitypackage`
  (other than `*.md`) since
  the last tag only build and test; they make no release.

## Architecture (read before changing behavior)

- `MainWindow.xaml.cs` (~160 lines) now only holds shared static state
  (`spotify`, `remoteControle`, `config`, etc.), the constructor, and window
  chrome (drag/close/minimize, particle-canvas rendering). What used to be
  ~2800 lines of mostly-duplicated code in that one file is split across
  sibling `partial class MainWindow` files by responsibility — all in the
  same namespace, so this is a physical split only, not a design change:
  - `MainWindow.ConfigIO.cs` — `genConfig`, `stopAll`, `saveAll`.
  - `MainWindow.VoiceMeeterPanel.cs` — the VoiceMeeter strip-panel builder
    (`LoadVMSettings`/`BuildVmStrip`, driven by the `vmEditionLayouts`/
    `vmStripRightMargins` tables instead of 5 hand-copied per-strip UI
    blocks) plus its event handlers (`VM_Controller_Loaded`,
    `vmValueChange`, `vmToggle`, `GetByUid`).
  - `MainWindow.ParameterEditor.cs` — the right-click "edit this OSC
    parameter path" popup shared by the VM/Spotify/Other panels
    (`ShowParameterEditor`/`HideParameterEditor`, parametrized on which
    `Panel` to use instead of three hand-copied methods).
  - `MainWindow.SpotifySettings.cs` — playback buttons and the client
    ID/secret settings UI.
  - `MainWindow.SttSettings.cs` — Whisper model/language pickers, the
    translate checkbox, and the clock.
  - `MainWindow.Settings.cs` — the ⚙ button opening `SettingsWindow` and
    `SetParticles`.
  - `MainWindow.Accessibility.cs` — screen-reader live announcements.
  Add new MainWindow-owned UI logic to whichever of these files it belongs
  with, or start a new `MainWindow.<Area>.cs` file for a genuinely new area,
  rather than growing `MainWindow.xaml.cs` back into a god object.
- Each integration runs its own polling loop on a background `Task` (no
  shared scheduler): `Update/updateSpotify.cs`, `Update/updateName.cs`,
  `Update/updateProgess.cs` (Spotify), `VoiceMeeter/RemoteControle.cs`
  (VoiceMeeter dirty-parameter polling), `Osc/VRCOSC.cs` (chatbox +
  avatar-parameter dispatch), `Wisper/Wisper.cs` + `NAudio/MicrophoneCapture.cs`
  (Whisper STT). All of them marshal UI updates back via
  `Application.Current.Dispatcher.Invoke`.
- Config: `Config/InterfaceConfig.cs` (`config.json`) and
  `Config/VRCParameterConfig.cs` (`vrc_config.json`), both POCOs deserialized
  from JSON stored at `%AppData%/VRC Handy/`. On first run, `MainWindow.genConfig`
  copies bundled defaults from `resource/config.json` / `resource/vrc_config.json`
  (embedded resources) and thereafter merges in any *new* keys added to the
  bundled defaults on every launch (additive migration, does not remove keys).
- `CrashHandler/CrashHandler.cs` wires global exception handlers
  (Dispatcher, AppDomain, TaskScheduler) that call the static
  `MainWindow.stopAll()` / `MainWindow.saveAll()` before optionally
  restarting. Any new background loop should be added to `stopAll()` or it
  won't be torn down on crash/exit.

## Known design constraints — don't "fix" without understanding why

- `MainWindow.remoteControle`, `spotify`, `wisper`, `config` etc. are static
  fields shared across the whole app (not DI). This is intentional given the
  app's size; don't introduce a DI container for a one-window app.
- `RemoteControle` (VoiceMeeter) is now genuinely optional, matching the
  README. `MainWindow`'s constructor wraps `new RemoteControle()` in a
  try/catch and leaves the static `remoteControle` field `null` if
  construction throws (VoiceMeeter not installed, per
  `VoiceMeeterPathHelper`'s registry/DLL lookup, or a Remote API login
  failure) instead of letting the app crash at startup. Every call site is
  null-guarded: `MainWindow.VoiceMeeterPanel.cs`'s `VM_Controller_Loaded`
  shows a "Voicemeeter not found!" message and returns before building any
  VM strip UI or starting the type-polling loop when `remoteControle` is
  null (so the VM strip controls and their event handlers are simply never
  created in that case); `Osc/VRCOSC.cs`'s `SyncParameter` skips the
  VoiceMeeter strip sync but still syncs Spotify state; and
  `MainWindow.ConfigIO.cs`'s `stopAll()` uses `remoteControle?.LogOut()`.
  The legacy `a-tg.*` NuGet wrappers are still replaced by the in-tree
  native wrapper in `VoiceMeeter/`. Keep new `remoteControle` call sites
  null-guarded rather than reintroducing the unconditional-presence
  assumption.
- The `Strip0`..`Strip4` config classes (`Config/VRCParameterConfig.cs`) are
  still five separate C# classes — not a `List<Strip>` — because
  `vrc_config.json` on disk has five separately-named top-level keys
  (`"Strip0": {...}`, `"Strip1": {...}`, ...) and collapsing that into an
  array would be a breaking config-format change. They no longer duplicate
  their field list by hand: all five now derive from one `Strip` base class
  declared in the same file. This is safe because the project serializes
  with plain `JsonConvert.SerializeObject`/`ToObject<T>` and no
  `TypeNameHandling` configured, so inheritance doesn't add `$type` metadata
  or otherwise change the JSON shape. Keep sharing fields via the base
  class, but don't collapse the five classes themselves without a
  deliberate migration.
- The matching UI-generation code in `MainWindow.VoiceMeeterPanel.cs` is
  likewise no longer duplicated per strip: `BuildVmStrip` builds one strip
  from the `vmEditionLayouts`/`vmStripRightMargins` tables. If you add a
  field to the `Strip` base class, wire its UI into `BuildVmStrip` rather
  than hand-copying a new per-strip block.

## Conventions already in the codebase

- Background loops use `CancellationTokenSource` + `Task.Run` + a manual
  `while (!ct.IsCancellationRequested) { ...; Thread.Sleep(N)/await Task.Delay(N); }`
  pattern (no `PeriodicTimer`/`System.Reactive`). Match this pattern for new
  loops rather than introducing a new one.
- UI writes from background threads always go through
  `control.Dispatcher.CheckAccess()` / `.Invoke(...)`, or the
  `Application.Current.Dispatcher.Invoke` equivalent for static/global state.
- Logging goes through `Logger/DebugLogger.cs` (`Log`/`LogWarning`/`LogError`),
  which writes to `Logs/log_<date>.txt` next to the executable — use it
  instead of `Console.WriteLine`/`Debug.WriteLine` directly.

## Gotchas fixed here (see git history / diff)

- `SpotifyAuth.runAuth()` used to block the UI thread with
  `Auth().GetAwaiter().GetResult()` while `Auth()` itself awaited
  UI-thread-marshaled work — a guaranteed deadlock on every Spotify login
  (startup and the "Connect Spotify" button). Now fire-and-forget.
- Spotify's `CurrentlyPlayingContext.Item` is `null` during ads and private
  sessions; several polling loops dereferenced it unconditionally. Now
  guarded with `track?.Item != null`.
- `ByteImageConverter.ByteToImage` left its `MemoryStream` open indefinitely
  (required by `BitmapImage` unless `CacheOption = OnLoad`) and returned an
  unfrozen `ImageSource` used from background threads. Fixed and frozen.
- Whisper model downloads (`Wisper.DownloadModel`) didn't dispose the
  download stream or the file handle.
- `MicrophoneCapture.WaveIn_DataAvailable` is `async void`; if Whisper
  inference takes longer than the 5s chunk interval, the next chunk started
  processing concurrently on the same non-reentrant `WhisperProcessor`. Now
  guarded to drop overlapping chunks instead of racing.
- `RemoteControle.LogOut()` is now idempotent (`_loggedOut` guard), and its
  constructor registers `AppDomain.ProcessExit` and `SystemEvents.SessionEnding`
  so the VoiceMeeter Remote API slot is released on exit paths that skip
  `Window_Closing` (`Environment.Exit`, logoff/shutdown). **This is best-effort
  only**: a hard kill (Task Manager "End Process", `taskkill /F`, a native
  crash, power loss) tears the process down before any more managed code can
  run, so no in-process fix can release the slot in that case — VoiceMeeter
  itself must be restarted to reclaim it. Don't present this as fully solving
  the leaked-slot issue; it narrows it to genuinely unrecoverable OS-level kills.
- The old `LoadVMSettings` hand-copied the same ~120 lines of control setup
  once per strip per VoiceMeeter edition (10 copies total). Three real bugs
  came out of that duplication and are now fixed by construction in
  `BuildVmStrip` (`MainWindow.VoiceMeeterPanel.cs`), which computes every
  strip's Uid from its actual index instead of a hand-typed literal:
  - Strip 0's gain-value label always read `Strip[1].Gain` in all three
    editions (display only; the slider itself was correct).
  - In "Standard" mode, Strip 1's A1/B1/Mute buttons were hardcoded green and
    never reflected real VoiceMeeter state.
  - In "Potato" mode, Strip 2's A1–A5 buttons showed Strip 1's on/off state
    on load (right-click editing was unaffected).
- `setVRCParameterMV` and `setVRCParameterSpotify` both computed their
  popup's overflow bounds from `Other_Controller.ActualWidth`/`ActualHeight`
  instead of their own panel's, copied from the third method
  (`setVRCParameterOther`). Fixed by consolidating all three into
  `ShowParameterEditor` (`MainWindow.ParameterEditor.cs`), which takes the
  panel as a parameter.
- `VoiceMeeterPathHelper.GetProgramFolder()`'s final "VoiceMeeter not found"
  exception used to only name the second (`Wow6432Node`) registry path it
  checked, because both lookups reused the same local variable. It now loops
  over an explicit `registryPaths` array and reports all of them.
- `MicrophoneCapture.TO_LANGUAGE_CODE` was a hand-written ~110-line reverse
  of `LANGUAGES` that could silently drift out of sync. Both dictionaries now
  live in `NAudio/WhisperLanguages.cs`; `TO_LANGUAGE_CODE` is computed from
  `LANGUAGES` plus a dozen genuine synonyms, and `MicrophoneCapture` exposes
  both as forwarding properties so existing call sites don't change.
- `CrashHandler.cs`'s three unhandled-exception handlers each duplicated the
  same log/notify/stop/save/restart sequence. Consolidated into one
  `HandleFatalException` helper.
- `MainWindow`'s constructor used to call `new RemoteControle()`
  unconditionally, so a machine without VoiceMeeter installed threw out of
  the constructor and the app never got past startup, contradicting the
  README's "VoiceMeeter is optional". The constructor now catches that
  failure, leaves `remoteControle` `null`, and logs a warning; every read of
  `remoteControle` elsewhere is null-guarded (see "Known design constraints"
  above for exactly where).

- Spotify: the redirect URI is `http://127.0.0.1:5656/callback` (Spotify
  rejects `localhost` as insecure). The client uses
  `AuthorizationCodeAuthenticator` so the 1-hour token refreshes itself.
  The login opens in the default browser (no CefSharp); the token is saved
  to `%AppData%/VRC Handy/spotify_token.json` and reused at startup (the
  Connect button always logs in fresh). The polling loops start only once.
- Unobserved task exceptions and handled UI-thread exceptions are only logged
  (plus a message box for the UI ones); they used to run `stopAll()` and leave
  a window with nothing running. A right-click on the title bar did that
  (`DragMove` throws for non-left buttons).
- `RemoteControle` serializes every native VoiceMeeter call (UI, polling and
  OSC threads, and `Logout`) on `apiLock` and skips calls after logout. Never
  hold `apiLock` across `Dispatcher.Invoke`: the UI thread takes it too.
- Polling loops catch per pass, so one bad value can't end a loop silently.
- Accessibility: controls carry `AutomationProperties.Name`; VM buttons also
  report "On"/"Off" (`SetVmButtonState`), not only green/red. Tab shows the
  `LimeFocusVisual` outline, and Menu key / Shift+F10 opens the same
  parameter editor as right-click. Give new controls a name and keep red at
  `#FF5555` (readable on the dark background). Alt shortcuts use "_" in
  Content (both custom templates set `RecognizesAccessKey`); the STT labels
  are `Label`s with `Target`. `MainWindow.Accessibility.cs` raises
  `LiveRegionChanged` for the STT status and avatar name (WPF's
  `LiveSetting` alone announces nothing). In the parameter editor Enter
  saves, Escape cancels, and focus returns to the control.
- Not adopted from "modern WPF" guidance on purpose: the Fluent theme would
  replace the custom look, and Host builder/MVVM Toolkit conflict with the
  static-state design above.
- The OSC parameter handler runs on the OSC receive thread and catches
  everything (an escaping exception ended the process). It is attached to
  the avatar loaded at startup, not only on avatar change.
- The chatbox clock and STT no longer require Spotify to be playing; STT
  shows only the latest transcript (it used to grow past VRChat's limit).
- `Wisper` runs start/stop in order on one task chain, so a restart can't
  free the engine the new start created; start failures reset the label.
- Config writes go through `ConfigFile.WriteAtomic` (temp file + move).
- The STT panel's "Runs on" dropdown (`MainWindow.SttSettings.cs`,
  `STTRuntime_Loaded`) lists only engines this PC can load, best first:
  "GPU (CUDA x.y)" (version from `cudaRuntimeGetVersion` of the loaded
  `cudart64_13.dll`), "GPU (Vulkan)" (when the driver provides
  `vulkan-1.dll`; covers AMD, Intel and NVIDIA cards too old for CUDA 13),
  and "CPU". The choice is `config.STT.Runtime` (`RuntimeLibrary` name; empty
  = best available) and `MicrophoneCapture` uses `[choice, Cpu]`. A "Get
  CUDA" button shows when the NVIDIA driver (`nvcuda.dll`) loads but the
  CUDA runtime doesn't. After start, the status reads "STT active (CUDA /
  Vulkan / CPU)" from Whisper's actual `RuntimeOptions.LoadedLibrary`. Update
  `CudaRuntimeDll` when upgrading Whisper.net to a build for another CUDA
  version. "Translate" sits next to Language as "→ English" to make room.
- CUDA 13 installs its DLLs to `%CUDA_PATH%\bin\x64` and does NOT add that to
  PATH, so nothing found `cudart64_13.dll` even with the toolkit installed.
  `MainWindow.AddCudaToPath()` (first line of the constructor) prepends it
  to the process PATH, using the machine-level `CUDA_PATH`.
- Whisper loads its native engine only once per process, so changing "Runs
  on" after STT has run shows "Restart app to switch".
- Models live in `<exe dir>\models` (`MainWindow.modelsDir`), not the
  working directory.

## Avatar package

`OscHandy.unitypackage` (repo root, user guide in `OscHandy-setup.md`) is a
VRChat avatar phone built with VRCFury and Modular Avatar. Its prefab uses
exactly the default `Handy/*` paths in `resource/vrc_config.json`, so those
defaults are a contract with the package: changing one breaks the phone for
users who never edited their config. The package is a binary built in Unity;
edit it there, not here.

## NuGet packages

Direct dependencies are declared with SDK-style `<PackageReference>` entries in
`VRC-OSC-Handy/VRC-OSC-Handy.csproj`.

The current direct set (see the .csproj for exact pins) includes
BuildSoft.OscCore 1.2.1.1, EmbedIO 3.5.2, NAudio 2.4.0, Newtonsoft.Json
13.0.4, SpotifyAPI.Web/Auth 7.4.2, VRCOscLib 1.6.0, and Whisper.net 1.9.1 with
its CPU, Windows CUDA and Vulkan runtime packages (publish strips the
arm64/x86/Linux engine copies). CefSharp (login window), log4net
(unused) and the CUDA 12 runtime (never loaded) were removed to shrink the
build from ~1.1 GB to ~155 MB. The old Framework-only `a-tg.*`
VoiceMeeter packages have been replaced by a small in-tree wrapper under
`VoiceMeeter/`.

`RemoteControle.cs` uses `Microsoft.Win32.SystemEvents` and
`VoiceMeeterPathHelper.cs` uses `Microsoft.Win32.Registry`, but neither needs
a `<PackageReference>`: for a `net10.0-windows` WPF app these come from the
Windows Desktop shared framework, not NuGet. Don't add explicit package
references for them.

Do not reintroduce `packages.config`, `App.config` (its binding redirects and
`<probing privatePath="lib"/>` were .NET Framework only), or manual
`HintPath` entries. For a clean restore, remove `bin/` and `obj/` and
run `dotnet restore` on Windows.

If you touch any of the above again, keep the fix local — this codebase
favors small, targeted patches over refactors (see `AGENTS.md` for the same
guidance framed for autonomous agents).
