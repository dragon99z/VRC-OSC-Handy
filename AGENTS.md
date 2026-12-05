# AGENTS.md

Instructions for autonomous coding agents (Codex, Claude Code, Copilot
Workspace, etc.) operating on this repository. See `CLAUDE.md` for a deeper
architectural walkthrough; this file is the quick operational contract.

## Environment reality check

- Windows-only WPF app targeting .NET 10 (`net10.0-windows`) and x64.
  VoiceMeeter and Whisper use native Windows components, so the application is
  not a cross-platform target. A Windows machine with the .NET 10 SDK / Visual
  Studio 2026 is the canonical build environment.
- A test project already exists (`VRC-OSC-Handy.Tests/`, xunit, wired into
  `VRC-OSC-Handy.sln`), but it only covers pure helper methods (`VRCOSC`'s
  math/formatting helpers, `MicrophoneCapture`'s language dictionaries,
  `Config/ConfigFile.MergeDefaults`, `AppUpdater.IsNewer`) —
  nothing that touches OSC/Spotify/VoiceMeeter/Whisper. Add tests there when
  you touch similar pure logic; don't invent a *second* test project, and
  don't try to unit-test the hardware/network-facing integrations. CI
  (`.github/workflows/build.yml`) builds and runs it on every push/PR to
  `master`.
- Restore is via SDK-style `<PackageReference>` entries in
  `VRC-OSC-Handy/VRC-OSC-Handy.csproj`. Do not reintroduce `packages.config` or
  the old Framework-style project.

## Scope discipline

- One project, one window, mostly static state by design (see `CLAUDE.md`).
  Don't introduce DI containers, MVVM frameworks, or a message bus to fix a
  small bug — match the existing imperative style.
- `MainWindow.xaml.cs` used to be one large, repetitive file (5 duplicated
  VoiceMeeter strip UI blocks mirroring a fixed hardware layout, plus 3
  duplicated parameter-popup methods). Both have since been consolidated into
  single parametrized implementations — see `CLAUDE.md`'s Architecture
  section — and the file is now split across several `partial class
  MainWindow` files by responsibility. Add new code to the file it belongs
  with rather than growing one file back into a god object, and don't
  reintroduce a hand-copied per-strip or per-panel block where a single
  parametrized one now exists.
- The `vrc_config.json` schema on disk still has five separately-named
  `Strip0`..`Strip4` keys — that hasn't changed and *is* still a real
  constraint. Don't collapse `Config/VRCParameterConfig.cs`'s five classes
  into a `List<Strip>`/dictionary without a deliberate migration, even though
  they now share a `Strip` base class internally (safe because the project
  serializes with no `TypeNameHandling` configured, so inheritance doesn't
  change the JSON shape).
- Prefer the smallest diff that fixes the actual defect. This repo has a lot
  of copy-pasted background-polling loops; fix the one you're asked about,
  and only apply the same fix elsewhere if the same bug is demonstrably
  present there too (state clearly which files you changed and why).

## Before changing a background loop or static field

1. Grep for every reader/writer of the static (`MainWindow.spotify`,
   `MainWindow.remoteControle`, `MainWindow.wisper`, `MainWindow.config`,
   etc.) — they're read from multiple background threads via
   `Application.Current.Dispatcher.Invoke`, so a change in one place can
   silently break another loop.
2. Any new long-running loop must be cancellable via a
   `CancellationTokenSource` and torn down in `MainWindow.stopAll()`, or it
   will leak past app shutdown/crash.
3. Any UI mutation from a non-UI thread must go through
   `Dispatcher.CheckAccess()`/`Invoke` — this is not optional, WPF will throw.

## VoiceMeeter is now genuinely optional (previously an unresolved gap)

`MainWindow`'s constructor wraps `remoteControle = new RemoteControle()` in a
try/catch: `RemoteControle`'s constructor throws when VoiceMeeter isn't
installed (`VoiceMeeterPathHelper`'s registry/DLL lookup) or when the Remote
API login fails, and the catch leaves `MainWindow.remoteControle` `null`
instead of letting that exception take down the whole app at startup. Every
call site that reads `remoteControle` is null-guarded to degrade gracefully
instead of throwing:

- `MainWindow.VoiceMeeterPanel.cs`'s `VM_Controller_Loaded` shows the same
  "Voicemeeter not found!" message `LoadVMSettings` already used for an
  unrecognized edition (factored into a shared `ShowVoiceMeeterNotFound()`
  helper) and returns before touching `remoteControle` or starting the
  background type-polling `Task`. The VM strip UI (`BuildVmStrip`/
  `AddVmToggleButton`) and its event handlers (`vmValueChange`/`vmToggle`)
  are therefore only ever reachable when `remoteControle` is non-null,
  because they're only wired up from inside that same guarded path.
- `Osc/VRCOSC.cs`'s `SyncParameter` skips the VoiceMeeter strip sync when
  `remoteControle` is null but still syncs Spotify state, matching the
  existing `remoteControle != null` guard already used for
  `HandleStripParameter`.
- `MainWindow.ConfigIO.cs`'s `stopAll()` calls `remoteControle?.LogOut()`.

If you touch any of these call sites again, keep them null-safe rather than
reverting to the old unconditional-VoiceMeeter assumption. The legacy
`a-tg.*` NuGet wrappers are still not used; the modern project's native
wrapper stays in `VoiceMeeter/VoiceMeeterRemoteApi.cs`.

## Already-fixed issues (don't reintroduce)

- `SpotifyAuth.runAuth()` must not call `.GetAwaiter().GetResult()` on a task
  that awaits UI-thread-marshaled work — it deadlocks the UI thread. Keep it
  fire-and-forget (`_ = Auth();`).
- Spotify's `track.Item` can be `null` (ads/private sessions) — always check
  `track?.Item != null` before switching on `track.Item.Type`.
- `ByteImageConverter.ByteToImage` must set `BitmapCacheOption.OnLoad` before
  `EndInit()` if the backing stream is going to be disposed, and should
  `Freeze()` the result since it's used from background threads.
- File/network streams (`Wisper.DownloadModel`, etc.) must be wrapped in
  `using` — several were previously left open.
- `MicrophoneCapture`'s Whisper `WhisperProcessor` is not safe for concurrent
  `ProcessAsync` calls; don't remove the `isProcessingChunk` guard in
  `WaveIn_DataAvailable`/`ProcessChunkAsync`.
- `RemoteControle.LogOut()` is idempotent and its constructor hooks
  `AppDomain.ProcessExit`/`SystemEvents.SessionEnding` to release the
  VoiceMeeter Remote API login slot on exit paths other than
  `Window_Closing`. Don't remove these hooks, and don't claim they fix a hard
  kill (Task Manager "End Process", `taskkill /F`, a native crash, power
  loss) — nothing in-process can run once the OS has torn the process down,
  so that case is a genuine, undocumented-by-us VoiceMeeter limitation, not
  something a code change here can close.
- The per-strip VoiceMeeter UI is built by `BuildVmStrip` in
  `MainWindow.VoiceMeeterPanel.cs` from the `vmEditionLayouts`/
  `vmStripRightMargins` tables, not by hand-copying a block per strip.
  Hand-copied per-strip blocks are exactly what caused three real bugs
  before this was consolidated: Strip 0's gain readout always showed
  Strip 1's value, Strip 1's buttons never reflected real state in
  "Standard" mode, and Strip 2's buttons showed Strip 1's initial state in
  "Potato" mode. Don't reintroduce hand-copied per-strip code.
- The three parameter-popup methods (`setVRCParameterMV`/`Spotify`/`Other`)
  are consolidated into `ShowParameterEditor` in
  `MainWindow.ParameterEditor.cs`, parametrized on which `Panel` to use. The
  old copies had a real bug where two of the three used `Other_Controller`'s
  bounds for their own popup's overflow math. Don't reintroduce separate
  per-panel copies of this method.
- `VoiceMeeterPathHelper.GetProgramFolder()`'s registry lookup is a loop over
  a `registryPaths` array, not two copy-pasted lookups — the old version's
  final "not found" exception only ever named the *second* path it checked,
  because both lookups reused the same local variable. Keep the loop so the
  error message (and any future third fallback path) stays accurate.
- `MicrophoneCapture.LANGUAGES`/`TO_LANGUAGE_CODE` now live in
  `NAudio/WhisperLanguages.cs`; `MicrophoneCapture` just forwards to them so
  existing call sites (including the test project) keep compiling.
  `TO_LANGUAGE_CODE` is derived from `LANGUAGES` plus a short synonym list,
  not hand-duplicated — don't hand-write a second reverse dictionary that can
  drift out of sync.
- `CrashHandler.cs`'s three unhandled-exception handlers
  (`OnDispatcherUnhandledException`/`OnDomainUnhandledException`/
  `OnTaskSchedulerUnobservedTaskException`) share one `HandleFatalException`
  (log, notify, stop, save, maybe restart). Don't re-duplicate that sequence
  per handler.

## NuGet packages

This is now an SDK-style project using `<PackageReference>` in
`VRC-OSC-Handy/VRC-OSC-Handy.csproj`. Keep direct dependency versions pinned
there and let NuGet resolve transitive dependencies.

- There is no embedded browser any more: the Spotify login opens in the
  user's default browser (CefSharp was ~400 MB just for that window).
- Whisper uses the CPU, Windows CUDA (13) and Vulkan runtime packages, one
  per entry of the STT "Runs on" dropdown. Don't add the CUDA 12 runtime back
  (~540 MB): CUDA 13 covers current NVIDIA cards and Vulkan covers the rest.
- `dotnet publish` moves every library into `lib\`
  (`MoveLibrariesToLibFolder` in the .csproj); `LibFolder.cs` resolves them
  at runtime. `GenerateDependencyFile` is off because deps.json can't
  describe that layout.
- The legacy `a-tg.VmrapiDynWrap` / `a-tg.UnmanagedLibWrap` packages are not
  used. Their required subset of the VoiceMeeter Remote API is implemented in
  source under `VoiceMeeter/` using `NativeLibrary`.
- There is no `packages.config` restore step — the SDK-style project
  restores via `<PackageReference>` only. Don't add Framework-style
  references back.

When changing dependencies, prefer direct PackageReference changes and then
perform a clean NuGet restore. Do not add back Framework-only reference paths
or package imports from the old project format.

## Releases, installer and auto update

- A successful push to `master` that changes the app since the last tag
  (anything under `VRC-OSC-Handy/`, `installer/` or `OscHandy.unitypackage`
  except `*.md`) makes CI tag the next `vX.Y.Z` and publish a GitHub release
  (zip, setup, web setup, `OscHandy.unitypackage`). Doc, test and CI-only pushes just build and test.
- `installer/VRC-OSC-Handy.iss`: keep `AppId` unchanged (it identifies the
  install for upgrades), and keep the zip named `VRC-OSC-Handy-win-x64.zip`
  without a tag — the web setup downloads it from a fixed
  `releases/latest/download/` URL.
- `Func/AppUpdater.cs` only runs for setup installs (`unins000.exe` next to
  the exe) and only picks releases that have a `*-Setup.exe` asset.
- The app writes `models\` and `Logs\` next to its exe; the installer grants
  users write access there. Keep new writable data under `%AppData%\VRC Handy\`
  instead.

## Avatar package (`OscHandy.unitypackage`)

The Unity package in the repo root (setup in `OscHandy-setup.md`) is the
avatar side of the app. Its prefab drives exactly the default `Handy/*`
paths in `resource/vrc_config.json`. Changing or removing a default path
there breaks the phone for everyone who didn't edit their config, so treat
those defaults as a public contract.

## Commit hygiene

- Keep C# and doc changes in separate, clearly described commits/PRs where
  practical.
- Update `CLAUDE.md`/this file if you change an architectural assumption
  described here (e.g., if you do make VoiceMeeter truly optional).
