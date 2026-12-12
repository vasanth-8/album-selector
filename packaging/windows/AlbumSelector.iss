#ifndef AppVersion
  #error AppVersion must be supplied from version.json by the build script
#endif
#ifndef AppArch
  #define AppArch "x64"
#endif
#ifndef NumericVersion
  #define NumericVersion AppVersion
#endif
#ifndef PublishDir
  #define PublishDir "..\..\artifacts\publish\win-x64"
#endif
#ifndef ReleaseDir
  #define ReleaseDir "..\..\release"
#endif
[Setup]
AppId={{618B0AB0-6233-4CD0-9D38-A267DF73D3BA}
AppName=Album Selector
AppVersion={#AppVersion}
VersionInfoVersion={#NumericVersion}
AppPublisher=Album Selector
DefaultDirName={localappdata}\Programs\AlbumSelector
DefaultGroupName=Album Selector
PrivilegesRequired=lowest
#if AppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
MinVersion=10.0.22621
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19045
#endif
OutputDir={#ReleaseDir}
OutputBaseFilename=AlbumSelector-Windows-{#AppArch}-Setup
SetupIconFile=..\..\assets\album-selector.ico
UninstallDisplayIcon={app}\AlbumSelector.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
ChangesAssociations=yes
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Album Selector"; Filename: "{app}\AlbumSelector.exe"
Name: "{autodesktop}\Album Selector"; Filename: "{app}\AlbumSelector.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Classes\.albumproject\OpenWithProgids"; ValueType: string; ValueName: "AlbumSelector.Project"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\AlbumSelector.Project"; ValueType: string; ValueData: "Album Selector Project"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\AlbumSelector.Project\DefaultIcon"; ValueType: string; ValueData: "{app}\AlbumSelector.exe,0"
Root: HKCU; Subkey: "Software\Classes\AlbumSelector.Project\shell\open\command"; ValueType: string; ValueData: """{app}\AlbumSelector.exe"" ""%1"""
[Run]
Filename: "{app}\AlbumSelector.exe"; Description: "Launch Album Selector"; Flags: nowait postinstall skipifsilent
