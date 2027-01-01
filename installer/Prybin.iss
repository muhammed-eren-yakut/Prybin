#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{B8E6A4C2-7F31-4D9A-9E4B-6C5A2D1F8E30}
AppName=Prybin
AppVersion={#AppVersion}
AppVerName=Prybin {#AppVersion}
AppPublisher=Muhammed Eren Yakut
AppPublisherURL=https://github.com/muhammed-eren-yakut/Prybin
AppSupportURL=https://github.com/muhammed-eren-yakut/Prybin/issues
DefaultDirName={autopf}\Prybin
DefaultGroupName=Prybin
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
SetupIconFile=..\src\Prybin.App\Assets\Prybin.ico
UninstallDisplayIcon={app}\Prybin.exe
UninstallDisplayName=Prybin
OutputDir=..\publish\win-x64
OutputBaseFilename=Prybin-Setup-v{#AppVersion}-win-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\win-x64\Prybin.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Prybin"; Filename: "{app}\Prybin.exe"
Name: "{autodesktop}\Prybin"; Filename: "{app}\Prybin.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Prybin.exe"; Description: "{cm:LaunchProgram,Prybin}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Exts: array[0..7] of string;
  I: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Prybin');
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\*\shell\Prybin');

    Exts[0] := '.pdf';
    Exts[1] := '.docx';
    Exts[2] := '.pptx';
    Exts[3] := '.xlsx';
    Exts[4] := '.epub';
    Exts[5] := '.odt';
    Exts[6] := '.odp';
    Exts[7] := '.ods';

    for I := 0 to 7 do
    begin
      RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\SystemFileAssociations\' + Exts[I] + '\shell\Prybin');
    end;
  end;
end;
