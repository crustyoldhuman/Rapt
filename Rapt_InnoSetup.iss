#define AppVer "1.8.0.0"
#define AppVerShort "1.8.0"

[Setup]
AppName=Rapt
UninstallDisplayName=Rapt
AppVersion={#AppVer}
AppPublisher=crustyoldhuman
AppPublisherURL=https://www.twitch.tv/crustyoldhuman
DisableWelcomePage=no
DisableDirPage=no
UsePreviousAppDir=yes
DirExistsWarning=no
DefaultDirName={autopf}\Rapt
OutputDir=BuildOutputs
OutputBaseFilename=Rapt_{#AppVer}_Setup
LicenseFile=LICENSE.txt
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
ChangesAssociations=yes
VersionInfoVersion=1.0.0.0
VersionInfoDescription=Rapt Setup Wizard

; [Styling]
WizardStyle=modern includetitlebar hidebevels dark windows11 excludelightbuttons
; The big image on the left\/
WizardImageFile=SideImage.png
; The small logo in the top right\/
WizardSmallImageFile=TopImage.png
SetupIconFile=RaptIcon.ico
UninstallDisplayIcon={app}\RaptIcon.ico
WizardBackImageFile=SetupBackground.png
WizardBackImageOpacity=100

[LangOptions]
WelcomeFontName=Trebuchet MS
DialogFontSize=10

[Code]
procedure InitializeWizard;
var
  ExpandBy: Integer;
begin
  // Logic for widening the side image
  ExpandBy := ScaleX(50); 

  // 1. Widen the Welcome page image
  WizardForm.WizardBitmapImage.Width := WizardForm.WizardBitmapImage.Width + ExpandBy;
  
  // 2. Widen the Finished page image 
  WizardForm.WizardBitmapImage2.Width := WizardForm.WizardBitmapImage2.Width + ExpandBy;
  
  // 3. Shift the Welcome page text
  WizardForm.WelcomeLabel1.Left := WizardForm.WelcomeLabel1.Left + ExpandBy;
  WizardForm.WelcomeLabel1.Width := WizardForm.WelcomeLabel1.Width - ExpandBy;
  
  WizardForm.WelcomeLabel2.Left := WizardForm.WelcomeLabel2.Left + ExpandBy;
  WizardForm.WelcomeLabel2.Width := WizardForm.WelcomeLabel2.Width - ExpandBy;
  
  // 4. Shift the Finished page text
  WizardForm.FinishedHeadingLabel.Left := WizardForm.FinishedHeadingLabel.Left + ExpandBy;
  WizardForm.FinishedHeadingLabel.Width := WizardForm.FinishedHeadingLabel.Width - ExpandBy;
  
  WizardForm.FinishedLabel.Left := WizardForm.FinishedLabel.Left + ExpandBy;
  WizardForm.FinishedLabel.Width := WizardForm.FinishedLabel.Width - ExpandBy;

  // 5. Shift the "Launch" checkbox list on the Finished page
  WizardForm.RunList.Left := WizardForm.RunList.Left + ExpandBy;
  WizardForm.RunList.Width := WizardForm.RunList.Width - ExpandBy;

  // 6. Set custom font sizes for the Welcome page
  WizardForm.WelcomeLabel1.Font.Size := 18;
  WizardForm.WelcomeLabel2.Font.Size := 11;
  
  // 7. Set custom font sizes for the Finished page
  WizardForm.FinishedHeadingLabel.Font.Size := 18;
  WizardForm.FinishedLabel.Font.Size := 11;
end;

function AnyFileAssocSelected: Boolean;
begin
  Result :=
    WizardIsTaskSelected('fileassoc') or
    WizardIsTaskSelected('fileassoc\mp4') or
    WizardIsTaskSelected('fileassoc\mkv') or
    WizardIsTaskSelected('fileassoc\webm') or
    WizardIsTaskSelected('fileassoc\mov') or
    WizardIsTaskSelected('fileassoc\m4v') or
    WizardIsTaskSelected('fileassoc\mp3') or
    WizardIsTaskSelected('fileassoc\wav') or
    WizardIsTaskSelected('fileassoc\m4a') or
    WizardIsTaskSelected('fileassoc\flac') or
    WizardIsTaskSelected('fileassoc\aac') or
    WizardIsTaskSelected('fileassoc\ogg') or
    WizardIsTaskSelected('fileassoc\opus') or
    WizardIsTaskSelected('fileassoc\wma') or
    WizardIsTaskSelected('fileassoc\ac3') or
    WizardIsTaskSelected('fileassoc\dts') or
    WizardIsTaskSelected('fileassoc\mka') or
    WizardIsTaskSelected('fileassoc\aif') or
    WizardIsTaskSelected('fileassoc\aiff');
end;

function GetDefaultAppsUri(Param: string): string;
var
  Version: TWindowsVersion;
begin
  GetWindowsVersionEx(Version);
  if (Version.Major > 10) or ((Version.Major = 10) and (Version.Build >= 22000)) then
  begin
    if IsAdminInstallMode then
      Result := 'ms-settings:defaultapps?registeredAppMachine=Rapt'
    else
      Result := 'ms-settings:defaultapps?registeredAppUser=Rapt';
  end
  else
    Result := 'ms-settings:defaultapps';
end;

function TryGetAdminUninstallExe(var UninstallExe: String): Boolean;
var
  UninstallString: String;
  Key: String;
begin
  Result := False;
  UninstallString := '';
  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Rapt_is1';

  if IsWin64 then
  begin
    Result := RegQueryStringValue(HKLM64, Key, 'UninstallString', UninstallString);
    if not Result then
      Result := RegQueryStringValue(HKLM32, Key, 'UninstallString', UninstallString);
  end
  else
    Result := RegQueryStringValue(HKLM, Key, 'UninstallString', UninstallString);

  if Result then
  begin
    UninstallExe := RemoveQuotes(Trim(UninstallString));
    Result := (UninstallExe <> '') and FileExists(UninstallExe);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  UninstallExe: String;
  DataDir: String;
  BackupDir: String;
  HasPlaylist: Boolean;
  HasAccent: Boolean;
  ErrorCode: Integer;
  WaitMs: Integer;
begin
  Result := '';

  if not TryGetAdminUninstallExe(UninstallExe) then
    Exit;

  DataDir := ExpandConstant('{localappdata}\Rapt');
  BackupDir := ExpandConstant('{tmp}\RaptMigrationBackup');
  HasPlaylist := FileExists(DataDir + '\playlist.json');
  HasAccent := FileExists(DataDir + '\accent.json');

  if HasPlaylist or HasAccent then
  begin
    ForceDirectories(BackupDir);
    if HasPlaylist then
      HasPlaylist := CopyFile(DataDir + '\playlist.json', BackupDir + '\playlist.json', False);
    if HasAccent then
      HasAccent := CopyFile(DataDir + '\accent.json', BackupDir + '\accent.json', False);
  end;

  if not ShellExec('runas', UninstallExe, '/SILENT /NORESTART', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ErrorCode) then
  begin
    if ErrorCode = 1223 then
      Result := 'Administrator permission is required once to remove the previous system-wide installation of Rapt before installing the per-user version.'
    else
      Result := 'Failed to remove the previous system-wide installation of Rapt (' + SysErrorMessage(ErrorCode) + '). Please uninstall the previous version from Windows Settings and try again.';
    Exit;
  end;

  // Wait briefly for the cloned temp uninstaller to finish removing unins000.exe
  WaitMs := 0;
  while FileExists(UninstallExe) and (WaitMs < 5000) do
  begin
    Sleep(100);
    WaitMs := WaitMs + 100;
  end;

  if HasPlaylist or HasAccent then
  begin
    ForceDirectories(DataDir);
    if HasPlaylist and (not FileExists(DataDir + '\playlist.json')) then
      CopyFile(BackupDir + '\playlist.json', DataDir + '\playlist.json', False);
    if HasAccent and (not FileExists(DataDir + '\accent.json')) then
      CopyFile(BackupDir + '\accent.json', DataDir + '\accent.json', False);
  end;
end;

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

Name: "fileassoc"; Description: "Associate Rapt with media files"; GroupDescription: "File Associations:"; Flags: unchecked
Name: "fileassoc\mp4"; Description: ".mp4 video"; Flags: unchecked
Name: "fileassoc\mkv"; Description: ".mkv video"; Flags: unchecked
Name: "fileassoc\webm"; Description: ".webm video"; Flags: unchecked
Name: "fileassoc\mov"; Description: ".mov video"; Flags: unchecked
Name: "fileassoc\m4v"; Description: ".m4v video"; Flags: unchecked
Name: "fileassoc\mp3"; Description: ".mp3 audio"; Flags: unchecked
Name: "fileassoc\wav"; Description: ".wav audio"; Flags: unchecked
Name: "fileassoc\m4a"; Description: ".m4a audio"; Flags: unchecked
Name: "fileassoc\flac"; Description: ".flac audio"; Flags: unchecked
Name: "fileassoc\aac"; Description: ".aac audio"; Flags: unchecked
Name: "fileassoc\ogg"; Description: ".ogg audio"; Flags: unchecked
Name: "fileassoc\opus"; Description: ".opus audio"; Flags: unchecked
Name: "fileassoc\wma"; Description: ".wma audio"; Flags: unchecked
Name: "fileassoc\ac3"; Description: ".ac3 audio"; Flags: unchecked
Name: "fileassoc\dts"; Description: ".dts audio"; Flags: unchecked
Name: "fileassoc\mka"; Description: ".mka audio"; Flags: unchecked
Name: "fileassoc\aif"; Description: ".aif audio"; Flags: unchecked
Name: "fileassoc\aiff"; Description: ".aiff audio"; Flags: unchecked

[Files]
Source: "BuildOutputs\Publish\*"; DestDir: "{app}"; Excludes: "*.pdb, appsettings.Development.json, *.env"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Rapt"; Filename: "{app}\Rapt.exe"
Name: "{autodesktop}\Rapt"; Filename: "{app}\Rapt.exe"; Tasks: desktopicon

[Registry]
; Register the application ProgID and App Entry
Root: HKA; Subkey: "Software\Classes\Rapt.Media"; ValueType: string; ValueName: ""; ValueData: "Rapt Media File"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Rapt.Media\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\RaptIcon.ico"
Root: HKA; Subkey: "Software\Classes\Rapt.Media\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Rapt.exe"" ""%1"""

Root: HKA; Subkey: "Software\Classes\Applications\Rapt.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Rapt"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\Rapt.exe\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\RaptIcon.ico"
Root: HKA; Subkey: "Software\Classes\Applications\Rapt.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Rapt.exe"" ""%1"""

; Register application capabilities for Windows Default Apps
Root: HKA; Subkey: "Software\Rapt"; Flags: uninsdeletekeyifempty
Root: HKA; Subkey: "Software\Rapt\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "Rapt"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Rapt\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Rapt Video Player"
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "Rapt"; ValueData: "Software\Rapt\Capabilities"; Flags: uninsdeletevalue

; Video Extensions (Default Apps capability + Open With + optional default claim if no UserChoice lock exists)
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mp4"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mkv"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".webm"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mov"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".m4v"; ValueData: "Rapt.Media"

Root: HKA; Subkey: "Software\Classes\.mp4\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.mkv\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.webm\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.mov\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.m4v\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue

Root: HKA; Subkey: "Software\Classes\.mp4"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\mp4
Root: HKA; Subkey: "Software\Classes\.mkv"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\mkv
Root: HKA; Subkey: "Software\Classes\.webm"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\webm
Root: HKA; Subkey: "Software\Classes\.mov"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\mov
Root: HKA; Subkey: "Software\Classes\.m4v"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\m4v

; Audio Extensions
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mp3"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wav"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".m4a"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".flac"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".aac"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".ogg"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".opus"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wma"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".ac3"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".dts"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mka"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".aif"; ValueData: "Rapt.Media"
Root: HKA; Subkey: "Software\Rapt\Capabilities\FileAssociations"; ValueType: string; ValueName: ".aiff"; ValueData: "Rapt.Media"

Root: HKA; Subkey: "Software\Classes\.mp3\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.wav\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.m4a\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.flac\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.aac\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.ogg\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.opus\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.wma\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.ac3\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.dts\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.mka\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.aif\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.aiff\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue

Root: HKA; Subkey: "Software\Classes\.mp3"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\mp3
Root: HKA; Subkey: "Software\Classes\.wav"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\wav
Root: HKA; Subkey: "Software\Classes\.m4a"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\m4a
Root: HKA; Subkey: "Software\Classes\.flac"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\flac
Root: HKA; Subkey: "Software\Classes\.aac"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\aac
Root: HKA; Subkey: "Software\Classes\.ogg"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\ogg
Root: HKA; Subkey: "Software\Classes\.opus"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\opus
Root: HKA; Subkey: "Software\Classes\.wma"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\wma
Root: HKA; Subkey: "Software\Classes\.ac3"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\ac3
Root: HKA; Subkey: "Software\Classes\.dts"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\dts
Root: HKA; Subkey: "Software\Classes\.mka"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\mka
Root: HKA; Subkey: "Software\Classes\.aif"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\aif
Root: HKA; Subkey: "Software\Classes\.aiff"; ValueType: string; ValueName: ""; ValueData: "Rapt.Media"; Flags: uninsdeletevalue; Tasks: fileassoc\aiff

; Subtitle Extensions (Open With only; do not overwrite default editor)
Root: HKA; Subkey: "Software\Classes\.srt\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.vtt\OpenWithProgids"; ValueType: string; ValueName: "Rapt.Media"; ValueData: ""; Flags: uninsdeletevalue

[Messages]
SetupWindowTitle=Rapt v{#AppVerShort} Installation
WelcomeLabel1=Hello from Rapt v{#AppVerShort}!
WelcomeLabel2=Welcome to the Rapt self-installation wizard.%n%nRapt is a media player made specifically for immersive, dark room playback with a modern subtitle engine & default Super Resolution on supported GPU's.%n%nPlease close other programs before using this installer.
ClickNext=Click "Next" below to proceed with the installation process.
WizardLicense=Rapt License Agreement
LicenseLabel=You must accept the terms before continuing with the installation.
LicenseLabel3=Rapt is free, open-source software. You may use or modify it however you like, provided any distributed versions are shared under the same open-source terms.
LicenseAccepted=Accept license agreement
LicenseNotAccepted=Reject license agreement
WizardSelectDir=Where do you want to install Rapt?
SelectDirectoryLabel=Select installation location below
SelectDirLabel3=To install to the default location click "Next" at the bottom corner to proceed.
SelectDirBrowseLabel=To install a custom location click the "Browse" button below and select your installation folder.
BrowseDialogTitle=Rapt Installation Location
BrowseDialogLabel=Select the location to install Rapt from the folders below
DiskSpaceMBLabel=Rapt needs at least [mb] MB of disk space.
CannotInstallToNetworkDrive=Rapt does not support installing to network drives
CannotInstallToUNCPath=Rapt does not support installing to UNC paths
DirExists=The installation path to %1 already exists! If you're trying to reinstall/update Rapt this is probably fine. If not, beware of the contents getting overwritten!%n%nShould we continue installing Rapt to this location?
WizardSelectTasks=Additional Options
SelectTasksDesc=Desktop shortcut & file associations
SelectTasksLabel2=Select additional actions from the list below you'd like this installer to perform.
ReadyLabel1= 
ReadyLabel2a=If everything is correct, click "Install" below to start the file transfer.
WizardInstalling=Installing Rapt program files...
InstallingLabel=Carefully moving files around... I love this bit... oh, here we go...
WizardPreparing= Preparing setup...
PreparingDesc=The installer is getting everything ready to install Rapt...one moment...
ApplicationsFound=Shut down the running copy of Rapt yourself, or select "Close Rapt" from the options below
CloseApplications=Close Rapt
DontCloseApplications=Keep it open
WizardReady=Rapt is ready to install.
FinishedHeadingLabel=Rapt v{#AppVerShort}, obtained!
FinishedLabel=Installation complete! Rapt has successfully been installed on your machine.%n%nThank you for trying out my program. If you like it, please share it with a friend.
ClickFinish=Click "Finish" below to start using Rapt immediately. 
ExitSetupTitle=Installation interrupted
ExitSetupMessage=Are you sure you want to exit the Rapt installation?
ConfirmUninstall=Do you really want to remove Rapt?%n%nClick "Yes" to uninstall Rapt%nClick "No" to keep Rapt
UninstallAppFullTitle=Rapt Uninstallation
UninstalledAll=Rapt has been removed from your system
WizardUninstalling=Cleaning up this...getting rid of that...
UninstallStatusLabel=That's it! Rapt has been removed. 
StatusUninstalling=Removing Rapt files...
SetupAlreadyRunning=Rapt Installation is already running

[CustomMessages]
CreateDesktopIcon=Create desktop shortcut

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Rapt"

[Run]
Filename: "{app}\Rapt.exe"; Description: "{cm:LaunchProgram,Rapt}"; Flags: nowait postinstall skipifsilent runasoriginaluser
Filename: "{code:GetDefaultAppsUri}"; Description: "Open Windows Default Apps settings to finish setting file associations"; Flags: shellexec runasoriginaluser postinstall skipifsilent; Check: AnyFileAssocSelected
Filename: "https://www.twitch.tv/crustyoldhuman"; Description: "Check out Crustyoldhuman on Twitch"; Flags: shellexec runasoriginaluser postinstall unchecked
Filename: "https://www.youtube.com/@crustyoldhuman"; Description: "Check out Crustyoldhuman on YouTube"; Flags: shellexec runasoriginaluser postinstall unchecked