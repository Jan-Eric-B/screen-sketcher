#define MyAppName "ScreenSketcher"
#define MyAppPublisher "Jan-Eric-B"
#define MyAppURL "https://github.com/Jan-Eric-B/screen-sketcher"
#define MyAppExeName "ScreenSketcher.exe"
#define MyAppIcon "..\src\ScreenSketcher\Resources\Icons\Icon.ico"
; Must never change: Inno Setup uses it to recognize an existing installation, so a different value
; would install next to old versions (and leave them behind) instead of upgrading them
#define MyAppId "com.je.screensketcher"
; Output of: dotnet publish src/ScreenSketcher/ScreenSketcher.csproj -c Release -o publish
#define BuildDir "..\publish"
; The version is set once, in ScreenSketcher.csproj, and read from the published exe
#define MyAppExePath AddBackslash(SourcePath) + BuildDir + "\" + MyAppExeName
#define MyAppVersion GetStringFileInfo(MyAppExePath, "ProductVersion")
#define MyAppFileVersion GetFileVersion(MyAppExePath)

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
VersionInfoVersion={#MyAppFileVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
; Same name as SingleInstanceMutexName in App.xaml.cs: Setup and the uninstaller ask the user to close a running app
AppMutex=ScreenSketcher.SingleInstance
; Close a running app through the Restart Manager. It is not restarted afterwards: that needs the app to call
; RegisterApplicationRestart, which it does not; the "Launch ScreenSketcher" checkbox on the last page starts it again
CloseApplications=yes
RestartApplications=no
DefaultDirName={autopf}\{#MyAppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#MyAppExeName}
LicenseFile=..\LICENSE.txt
OutputDir=..\setup_output
OutputBaseFilename=ScreenSketcher_Setup_{#MyAppVersion}
SetupIconFile={#MyAppIcon}
; The exe is already compressed (EnableCompressionInSingleFile); lzma2 still shrinks the setup a little
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startup"; Description: "Start ScreenSketcher when Windows starts"; GroupDescription: "Startup:"

[InstallDelete]
; Remove files that earlier versions (0.0.x) installed next to the exe and that the current build no longer uses
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\ScreenSketcher.deps.json"
Type: files; Name: "{app}\ScreenSketcher.runtimeconfig.json"
Type: filesandordirs; Name: "{app}\Resources"

[Files]
; Self-contained single file, no other files needed
Source: "{#BuildDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: startup; Check: not IsAdminInstallMode
Name: "{commonstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: startup; Check: IsAdminInstallMode

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
