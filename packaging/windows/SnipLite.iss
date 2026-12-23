; Build using Inno Setup 6.7 or newer. All paths are supplied by release.ps1.
[Setup]
#ifdef InstallerTest
AppId=SnipLite.WizardChecks
UsePreviousAppDir=no
Uninstallable=no
DefaultDirName={#ReleaseDir}\test-install
#else
AppId={{9B806C3B-61E5-4515-B175-2BC83EE6386D}
DefaultDirName={localappdata}\Programs\SnipLite
#endif
AppName=SnipLite
AppVersion={#AppVersion}
AppPublisher=GxDongV
AppPublisherURL=https://github.com/GxDongV/SnipLite
AppSupportURL=https://github.com/GxDongV/SnipLite/issues
AppUpdatesURL=https://github.com/GxDongV/SnipLite/releases
DefaultGroupName=SnipLite
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=no
DirExistsWarning=no
DisableReadyPage=yes
ShowLanguageDialog=no
PrivilegesRequired=lowest
ChangesAssociations=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#ReleaseDir}
OutputBaseFilename=SnipLite-{#AppVersion}-win-x64-setup
SetupIconFile={#ProjectRoot}\logo\SnipLite.ico
UninstallDisplayIcon={app}\SnipLite.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
WizardSizePercent=100,100
SetupMutex=SnipLite.Setup
SetupLogging=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
SetupWindowTitle=SnipLite %1
StatusExtractFiles=SnipLite
StatusCreateIcons=SnipLite
StatusCreateDirs=SnipLite

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifdef ModelDir
Source: "{#ModelDir}\det.onnx"; DestDir: "{app}\OCR\Small-1.0.0"; Flags: ignoreversion
Source: "{#ModelDir}\rec.onnx"; DestDir: "{app}\OCR\Small-1.0.0"; Flags: ignoreversion
Source: "{#ModelDir}\dict.txt"; DestDir: "{app}\OCR\Small-1.0.0"; Flags: ignoreversion
#endif
#ifdef Offline
Source: "{#RuntimeDir}\windowsdesktop-runtime-10.0.16-win-x64.exe"; Flags: dontcopy nocompression
#endif

[InstallDelete]
#include "ObsoleteRuntimeFiles.iss"
#include "Legacy042.iss"

#ifndef InstallerTest
[Icons]
Name: "{group}\SnipLite"; Filename: "{app}\SnipLite.exe"
Name: "{group}\Uninstall SnipLite"; Filename: "{uninstallexe}"
Name: "{autodesktop}\SnipLite"; Filename: "{app}\SnipLite.exe"; Check: WantDesktop

[Run]
Filename: "{app}\SnipLite.exe"; Description: "{code:LaunchLabel}"; Flags: nowait postinstall skipifsilent unchecked
#endif

[Code]
#include "InstallWizard.iss"
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunCommand: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    { A portable copy may have taken over the same user registration. }
    if RegQueryStringValue(HKCU, 'Software\Classes\SnipLite.Image\shell\open\command', '', RunCommand) then
      if CompareText(RunCommand, '"' + ExpandConstant('{app}\SnipLite.exe') + '" --open "%1"') = 0 then
      begin
        RegDeleteValue(HKCU, 'Software\Classes\.png\OpenWithProgids', 'SnipLite.Image');
        RegDeleteValue(HKCU, 'Software\Classes\.jpg\OpenWithProgids', 'SnipLite.Image');
        RegDeleteValue(HKCU, 'Software\Classes\.jpeg\OpenWithProgids', 'SnipLite.Image');
        RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\SnipLite.Image');
      end;
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SnipLite', RunCommand) then
      if CompareText(RunCommand, '"' + ExpandConstant('{app}\SnipLite.exe') + '"') = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SnipLite');
  end;
end;
