; Inno Setup 6.5+ script. Build after `dotnet publish ... -o publish`:
;   ISCC.exe installer\VRC-OSC-Handy.iss        -> installer\Output\VRC-OSC-Handy-Setup.exe (app included)
;   ISCC.exe /DWeb installer\VRC-OSC-Handy.iss  -> installer\Output\VRC-OSC-Handy-WebSetup.exe (small; downloads
;                                                  the latest release's app zip while installing)
; Both share AppId, so either one upgrades or repairs an install made by the other.

; The version shown in Add/Remove Programs is the exe's (<Version> / -p:Version=).
#define AppVersion GetStringFileInfo(AddBackslash(SourcePath) + "..\publish\VRC-OSC-Handy.exe", "ProductVersion")

[Setup]
; Never change AppId: it is how upgrades and the uninstaller find an existing install.
AppId={{6C1E5B2A-8F3D-4E7A-9B21-4D5F0C7A1E93}
AppName=VRC OSC Handy
AppVersion={#AppVersion}
AppPublisher=dragon99z
; Per-user by default (%LOCALAPPDATA%\Programs); the first page offers "all users"
; (admin, Program Files). The folder can be changed on the next page.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\VRC OSC Handy
DisableDirPage=no
DefaultGroupName=VRC OSC Handy
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\VRC-OSC-Handy\resource\image.ico
UninstallDisplayIcon={app}\VRC-OSC-Handy.exe
#ifdef Web
OutputBaseFilename=VRC-OSC-Handy-WebSetup
; .zip needs the full 7-Zip extractor (is7z.dll); basic only reads .7z.
ArchiveExtraction=full
#else
OutputBaseFilename=VRC-OSC-Handy-Setup
#endif
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Tasks]
Name: "startmenu"; Description: "Create a &Start menu shortcut"; GroupDescription: "Shortcuts:"
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
#ifdef Web
; GitHub redirects this to the newest release's zip (CI uploads it under this fixed name).
; Extracted files are uninstalled like normal ones.
Source: "https://github.com/dragon99z/VRC-OSC-Handy/releases/latest/download/VRC-OSC-Handy-win-x64.zip"; DestName: "VRC-OSC-Handy-win-x64.zip"; DestDir: "{app}"; ExternalSize: 160000000; Flags: external download extractarchive ignoreversion recursesubdirs createallsubdirs
#else
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
#endif

[Dirs]
; The app writes Whisper models and logs next to its exe; Program Files is read-only for users.
Name: "{app}\models"; Permissions: users-modify
Name: "{app}\Logs"; Permissions: users-modify

[Icons]
Name: "{autoprograms}\VRC OSC Handy"; Filename: "{app}\VRC-OSC-Handy.exe"; Tasks: startmenu
Name: "{autodesktop}\VRC OSC Handy"; Filename: "{app}\VRC-OSC-Handy.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VRC-OSC-Handy.exe"; Description: "Launch VRC OSC Handy"; Flags: nowait postinstall skipifsilent
; The app's updater runs setup silently with /UPDATE=1 and has closed itself: start it again.
Filename: "{app}\VRC-OSC-Handy.exe"; Flags: nowait runasoriginaluser; Check: IsAppUpdate

[Code]
function IsAppUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;
#ifdef Web

// AppVersion is the release this web setup was built with, but it installs whatever
// is newest now: show the installed exe's version in Add/Remove Programs instead.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Version: String;
begin
  if (CurStep = ssPostInstall) and GetVersionNumbersString(ExpandConstant('{app}\VRC-OSC-Handy.exe'), Version) then
    RegWriteStringValue(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6C1E5B2A-8F3D-4E7A-9B21-4D5F0C7A1E93}_is1', // AppId without the {{ escape
      'DisplayVersion', Copy(Version, 1, Length(Version) - 2)); // "1.0.7.0" -> "1.0.7"
end;
#endif

[UninstallDelete]
; Downloaded models and logs weren't installed by setup, so remove them explicitly.
; Settings in %AppData%\VRC Handy are kept.
Type: filesandordirs; Name: "{app}\models"
Type: filesandordirs; Name: "{app}\Logs"
