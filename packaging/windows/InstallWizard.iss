#define RuntimeExe "windowsdesktop-runtime-10.0.16-win-x64.exe"
#define RuntimeHash "CB64D47D25E65B95D9A33ACACABC8742BF432DB2CC687E0642765566FC3A3FD3"
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  LicenseURL = 'https://github.com/GxDongV/SnipLite/blob/main/LICENSE';

var
  Surface: TPanel;
  Lang: TNewComboBox;
  Heading, Detail, Step, Status, FolderLabel: TNewStaticText;
  Meter: TNewProgressBar;
  DownloadProgress: TOutputProgressWizardPage;
  RuntimeButton, Browse: TNewButton;
  LicenseLink, LogLink: TNewLinkLabel;
  Desktop, Startup: TNewCheckBox;
  Folder: TNewEdit;
  English, Busy, CancelDownload, Downloading, RestartPending, AdminStartup: Boolean;
  Patch, ScreenID: Integer;
#ifdef InstallerTest
  TestReady: Boolean;
#endif

function L(Zh, En: String): String;
begin
  if English then Result := En else Result := Zh;
end;

function MatchesOld(const Name, Hash: String): Boolean;
var Path: String;
begin
  Path := ExpandConstant('{app}\') + Name;
  Result := False;
  if FileExists(Path) then Result := CompareText(GetSHA256OfFile(Path), Hash) = 0;
end;

function LatestPatch(const Base, DLL: String; UpperBound: Integer): Integer;
var Entry: TFindRec; S: String; N: Integer;
begin
  Result := -1;
  if FindFirst(Base + '\10.0.*', Entry) then
  try
    repeat
      S := Copy(Entry.Name, 6, Length(Entry.Name));
      N := StrToIntDef(S, -1);
      if (N > Result) and (N <= UpperBound) and (IntToStr(N) = S) and
         FileExists(Base + '\' + Entry.Name + '\' + DLL)
        then Result := N;
    until not FindNext(Entry);
  finally
    FindClose(Entry);
  end;
end;

function InstalledPatch: Integer;
var Root: String; Core: Integer;
begin
  Result := -1;
  if not RegQueryStringValue(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', Root)
    then Root := ExpandConstant('{commonpf64}\dotnet');
#ifdef InstallerTest
  Root := ExpandConstant('{param:ROOT|}');
  if TestReady then Root := ExpandConstant('{param:AFTER|}');
  if Root = '' then Root := ExpandConstant('{commonpf64}\dotnet');
#endif
  Root := AddBackslash(Root);
  if not FileExists(Root + 'dotnet.exe') then begin
    Log('Windows Desktop x64: dotnet.exe not found');
    exit;
  end;
  Core := LatestPatch(Root + 'shared\Microsoft.NETCore.App','coreclr.dll',2147483647);
  { A newer core can serve an older desktop patch. Never infer a desktop
    version from the core alone, or count a preview as a stable release. }
  Result := LatestPatch(Root + 'shared\Microsoft.WindowsDesktop.App','System.Windows.Forms.dll',Core);
  Log('Windows Desktop x64, .NET 10 patch = ' + IntToStr(Result));
end;

function WantDesktop: Boolean;
begin
  Result := Desktop.Checked;
end;

function LaunchLabel(Param: String): String;
begin
  Result := L('启动 SnipLite','Launch SnipLite');
end;

function OwnsRunEntry(const InstallDir: String): Boolean;
var Command: String; Found: Boolean;
begin
#ifdef InstallerTest
  Command := ExpandConstant('{param:TESTRUN|}');
  Found := Command <> '';
  Command := '"' + Command + '"';
#else
  Found := RegQueryStringValue(HKCU, RunKey, 'SnipLite', Command);
#endif
  if not Found then begin
    Result := False;
    Log('Startup Run entry: absent');
    exit;
  end;
  Result := (InstallDir <> '') and
    (CompareText(Command, '"' + AddBackslash(InstallDir) + 'SnipLite.exe"') = 0);
  if Result then Log('Startup Run entry: matches install folder')
  else Log('Startup Run entry: different command');
end;

function HasStartupTask: Boolean;
#ifdef InstallerTest
begin
  Result := ExpandConstant('{param:TESTADMIN|0}') = '1';
#else
var Service, Task: Variant;
begin
  Result := False;
  try
    Service := CreateOleObject('Schedule.Service');
    Service.Connect;
    Task := Service.GetFolder('\').GetTask('SnipLite.Startup');
    Result := Task.Enabled;
  except
    Result := False;
  end;
#endif
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
begin
  if (CurStep <> ssPostInstall) or WizardSilent then exit;
#ifndef InstallerTest
  if AdminStartup and not Startup.Checked then begin
    if not ShellExec('runas', ExpandConstant('{app}\SnipLite.exe'), '--startup-admin:off', ExpandConstant('{app}'),
        SW_SHOWNORMAL, ewWaitUntilTerminated, Code) or (Code <> 0) then begin
      Log('Failed to disable administrator startup: ' + IntToStr(Code));
      MsgBox(L('未关闭管理员开机启动，请在首选项中重试。','Could not disable administrator startup. Retry in Preferences.'),mbError,MB_OK);
      exit;
    end;
  end;
  if Startup.Checked and not AdminStartup then begin
    if not RegWriteStringValue(HKCU, RunKey, 'SnipLite', '"' + ExpandConstant('{app}\SnipLite.exe') + '"') then begin
      Log('Failed to write startup Run entry');
      MsgBox(L('未能设置开机启动，请在首选项中重试。','Could not enable startup. Try again in Preferences.'),mbError,MB_OK);
    end;
  end else if not Startup.Checked and OwnsRunEntry(ExpandConstant('{app}')) then
    if not RegDeleteValue(HKCU,RunKey,'SnipLite') then Log('Failed to remove startup Run entry');
#endif
end;

procedure RenderScreen;
var First, Options: Boolean;
begin
  First := ScreenID = wpWelcome;
  Options := ScreenID = wpSelectDir;
  WizardForm.Caption := L('安装 SnipLite','SnipLite Setup');
  WizardForm.CancelButton.Caption := L('取消','Cancel');
  WizardForm.BackButton.Caption := L('上一步','Back');
  Surface.Visible := First or Options;
  WizardForm.OuterNotebook.Visible := not Surface.Visible;
  if not Surface.Visible then exit;
  Surface.BringToFront;
  Detail.Visible := First;
  Status.Visible := First;
  Meter.Visible := First;
  RuntimeButton.Visible := First;
  Folder.Visible := Options;
  FolderLabel.Visible := Options;
  Browse.Visible := Options;
  Desktop.Visible := Options;
  Startup.Visible := Options;
  LicenseLink.Visible := Options;
  LogLink.Caption := '<a href="log">' + L('定位安装日志','Show setup log in folder') + '</a>';
  WizardForm.NextButton.Enabled := not Busy and not RestartPending and (Patch >= 0);
  if First then begin
    Step.Caption := L('运行环境','Runtime');
    Heading.Caption := L('SnipLite 运行环境','SnipLite runtime');
    WizardForm.NextButton.Caption := L('下一步','Next');
    Detail.Caption := L('缺少 .NET 10 桌面运行时 (x64)。请点击下方按钮，安装完成后会自动进入下一步。',
                        'The .NET 10 Desktop Runtime (x64) is missing. Setup will continue after installation.');
    Meter.Position := 0;
#ifdef Offline
    RuntimeButton.Caption := L('安装内置的 .NET 10.0.16','Install bundled .NET 10.0.16');
    Status.Caption := L('离线安装  ·  需要管理员权限','Offline installation  ·  Administrator approval required');
#else
    RuntimeButton.Caption := L('下载并安装 .NET 10.0.16','Download and install .NET 10.0.16');
    Status.Caption := L('微软官方下载  ·  57.24 MiB  ·  需要管理员权限','Microsoft download  ·  57.24 MiB  ·  Administrator approval required');
#endif
    if RestartPending then Status.Caption := L('请重启 Windows 后重新打开安装器。','Restart Windows and reopen setup.');
    RuntimeButton.Enabled := not Busy and not RestartPending;
  end else begin
    Step.Caption := L('安装选项','Options');
    Heading.Caption := L('安装 SnipLite','Install SnipLite');
#ifdef ModelDir
    Heading.Caption := Heading.Caption + L(' · 增强 OCR',' · Enhanced OCR');
#else
    Heading.Caption := Heading.Caption + L(' · 基础 OCR',' · Basic OCR');
#endif
    FolderLabel.Caption := L('安装位置','Install location');
    Browse.Caption := L('浏览…','Browse…');
    Desktop.Caption := L('创建桌面快捷方式','Create a desktop shortcut');
    Startup.Caption := L('开机自动启动 SnipLite','Start SnipLite when I sign in');
    if AdminStartup then Startup.Caption := L('开机自动启动 SnipLite（取消需管理员授权）','Start SnipLite when I sign in (approval required to disable)');
    LicenseLink.Caption := '<a href="' + LicenseURL + '">' +
      L('在 GitHub 查看开源许可证','View license on GitHub') + '</a>';
    WizardForm.NextButton.Caption := L('安装','Install');
  end;
  Log('Installer screen: ' + Step.Caption);
end;

procedure ChangeLanguage(Sender: TObject);
begin
  English := Lang.ItemIndex = 1;
  RenderScreen;
end;

procedure BrowseFolder(Sender: TObject);
var Dir: String;
begin
  Dir := Folder.Text;
  if BrowseForFolder(L('选择安装目录','Choose install location'), Dir, True) then Folder.Text := Dir;
end;

procedure FolderChanged(Sender: TObject);
begin
  WizardForm.DirEdit.Text := Trim(Folder.Text);
end;

procedure ViewLicense(Sender: TObject; const Link: String; LinkType: TSysLinkType);
var Code: Integer;
begin
  if Link <> LicenseURL then exit;
  if not ShellExecAsOriginalUser('open', LicenseURL, '', '', SW_SHOWNORMAL, ewNoWait, Code) then
    MsgBox(L('无法打开浏览器，请访问','Could not open the browser. Visit') + #13#10 + LicenseURL, mbInformation, MB_OK);
end;

procedure LocateLog(Sender: TObject; const Link: String; LinkType: TSysLinkType);
var Path: String; Code: Integer;
begin
  Path := ExpandConstant('{log}');
  { Setup still has the log open for writing. Select it without opening a partial copy. }
  if not ExecAsOriginalUser(ExpandConstant('{win}\explorer.exe'), '/select,"' + Path + '"', '',
      SW_SHOWNORMAL, ewNoWait, Code) then
    MsgBox(L('请手动打开安装日志','Open the setup log manually') + #13#10 + Path, mbInformation, MB_OK);
end;

function ReportDownload(const Url, FileName: String; const Done, Total: Int64): Boolean;
var Percent: Integer;
begin
  Result := not CancelDownload;
  if not Result then exit;
  Percent := Done * 100 div 60025416;
  if Percent > 100 then Percent := 100;
  if Meter.Position <> Percent then begin
    Meter.Position := Percent;
    Status.Caption := L('正在下载','Downloading') + '   ' + IntToStr(Percent) + '%    ·    ' +
      IntToStr(Done div 1048576) + ' / 57.24 MiB';
    if (Percent mod 10) = 0 then Log('Runtime download ' + IntToStr(Percent) + '%');
    Status.Update;
  end;
  { Let Inno process cancel and paint messages while the transfer runs. }
  DownloadProgress.SetProgress(Percent,100);
  Result := not CancelDownload;
end;

function CanceledByUser(Code: Integer): Boolean;
begin
  { MSI / Win32 codes, including their HRESULT_FROM_WIN32 forms. }
  Result := (Code = 1602) or (Code = 1223) or (Code = $80070642) or (Code = $800704C7);
end;

procedure InstallRuntime(Sender: TObject);
var Path, Error: String; Code: Integer; Canceled, Launched: Boolean;
begin
  if Busy or RestartPending then exit;
  Patch := InstalledPatch;
  if Patch >= 0 then begin
    WizardForm.NextButton.Enabled := True;
    WizardForm.NextButton.OnClick(WizardForm.NextButton);
    exit;
  end;
  Busy := True;
  Canceled := False;
  CancelDownload := False;
  RuntimeButton.Enabled := False;
  Lang.Enabled := False;
  WizardForm.NextButton.Enabled := False;
  Error := '';
  try
    try
      Path := ExpandConstant('{tmp}\{#RuntimeExe}');
      Meter.Position := 0;
#ifdef Offline
      Log('Extracting bundled runtime');
      Status.Caption := L('正在解压运行时…','Extracting runtime…');
      Status.Update;
      if not FileExists(Path) then ExtractTemporaryFile('{#RuntimeExe}');
#else
      Log('Downloading runtime from Microsoft');
      Downloading := True;
      { SetProgress only processes input while this page is active. Keep
        the runtime panel in front and enable just the cancel action. }
      DownloadProgress.Show;
      try
        Status.Caption := L('正在连接微软下载服务器…','Connecting to Microsoft…');
        WizardForm.CancelButton.Caption := L('取消下载','Cancel download');
        WizardForm.CancelButton.Visible := True;
        WizardForm.CancelButton.Enabled := True;
        WizardForm.Refresh;
        DownloadTemporaryFile('https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/{#RuntimeExe}',
          '{#RuntimeExe}', '{#RuntimeHash}', @ReportDownload);
      finally
        Downloading := False;
        DownloadProgress.Hide;
      end;
      if CancelDownload then RaiseException(L('下载已取消','Download canceled'));
#endif
      Status.Caption := L('正在校验安装包…','Verifying installer…');
      Status.Update;
      if CompareText(GetSHA256OfFile(Path),'{#RuntimeHash}') <> 0 then
        RaiseException(L('文件校验失败，请重试。','File verification failed. Please retry.'));
      Log('Runtime installer hash OK');
      Meter.Position := 100;
      Status.Caption := L('正在安装，请确认 Windows 管理员授权。','Installing. Approve the Windows administrator prompt.');
      WizardForm.CancelButton.Enabled := False;
      WizardForm.Refresh;
#ifdef InstallerTest
      Code := StrToIntDef(ExpandConstant('{param:RESULT|1223}'),1223);
      Launched := Code <> 1223;
      TestReady := Code = 0;
      Log('Test return code ' + IntToStr(Code));
#else
      Launched := ShellExec('runas', Path, '/install /passive /norestart', ExpandConstant('{tmp}'),
        SW_SHOWNORMAL, ewWaitUntilTerminated, Code);
#endif
      if not Launched then begin
        Log('Microsoft installer launch failed: ' + IntToStr(Code));
        Canceled := CanceledByUser(Code);
        if Canceled then RaiseException(L('已取消管理员授权，可以重试。','Administrator approval canceled. You can retry.'));
        RaiseException(SysErrorMessage(Code));
      end;
      Log('Microsoft installer exit code ' + IntToStr(Code));
      Canceled := CanceledByUser(Code);
      if Canceled then RaiseException(L('已取消 .NET 安装，可以重试。','.NET installation canceled. You can retry.'));
      if Code = 3010 then begin
        RestartPending := True;
        RaiseException(L('请重启 Windows 后重新打开安装器。','Restart Windows and reopen setup.'));
      end;
      if Code <> 0 then RaiseException(L('安装未完成，返回码 ','Installation failed. Exit code ') + IntToStr(Code));
      Patch := InstalledPatch;
      if Patch < 0 then RaiseException(L('未检测到 .NET 10 桌面运行时，请重试。','.NET 10 Desktop Runtime not detected. Retry installation.'));
      Log('Desktop runtime verified.');
    except
      Error := GetExceptionMessage;
      Log('Runtime setup stopped: ' + Error);
    end;
  finally
    Busy := False;
    Downloading := False;
    Lang.Enabled := True;
    WizardForm.CancelButton.Enabled := True;
    RenderScreen;
  end;
  if Error <> '' then begin
    if CancelDownload then Status.Caption := L('已取消下载，可以重试。','Download canceled. You can retry.')
    else if Canceled or RestartPending then Status.Caption := Error
    else begin
      Status.Caption := L('安装未完成。','Installation incomplete.');
      SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
    end;
  end else WizardForm.NextButton.OnClick(WizardForm.NextButton);
end;

function TextAt(Y, H: Integer): TNewStaticText;
begin
  Result := TNewStaticText.Create(WizardForm);
  Result.Parent := Surface;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.SetBounds(ScaleX(24),ScaleY(Y),Surface.Width - ScaleX(48),ScaleY(H));
end;

function ActionAt(X,Y,W,H: Integer; Handler: TNotifyEvent): TNewButton;
begin
  Result := TNewButton.Create(WizardForm);
  Result.Parent := Surface;
  Result.SetBounds(X,ScaleY(Y),W,ScaleY(H));
  Result.OnClick := Handler;
end;

procedure InitializeWizard;
var X, W: Integer;
begin
  Log('SnipLite {#AppVersion}: initializing wizard');
#ifdef Offline
  Log('Runtime source: bundled');
#else
  Log('Runtime source: online');
#endif
  Patch := InstalledPatch;
  if Patch < 0 then Log('Missing .NET 10 Desktop Runtime x64');
  AdminStartup := HasStartupTask;
  if AdminStartup then Log('Administrator startup task enabled');
  DownloadProgress := CreateOutputProgressPage('SnipLite', '.NET 10');
  Surface := TPanel.Create(WizardForm);
  Surface.Parent := WizardForm;
  Surface.SetBounds(0,0,WizardForm.ClientWidth,WizardForm.Bevel.Top);
  Surface.BevelOuter := bvNone;
  Surface.ParentBackground := False;
  Surface.Color := clWindow;
  X := ScaleX(24);
  W := Surface.Width - 2 * X;
  Lang := TNewComboBox.Create(WizardForm);
  Lang.Parent := Surface;
  Lang.Style := csDropDownList;
  Lang.SetBounds(X,ScaleY(15),ScaleX(100),ScaleY(24));
  Lang.Items.Add('简体中文');
  Lang.Items.Add('English');
  Lang.ItemIndex := 0;
  Lang.OnChange := @ChangeLanguage;
  Step := TextAt(18,24);
  Step.Left := X + ScaleX(114);
  Step.Width := W - ScaleX(114);
  Step.Alignment := taRightJustify;
  Step.Font.Color := $AB6200;
  Heading := TextAt(56,32);
  Heading.Font.Size := 15;
  Heading.Font.Style := [fsBold];
  Detail := TextAt(98,50);
  Meter := TNewProgressBar.Create(WizardForm);
  Meter.Parent := Surface;
  Meter.SetBounds(X,ScaleY(149),W,ScaleY(11));
  Meter.Max := 100;
  Status := TextAt(170,38);
  RuntimeButton := ActionAt(X,211,W,33,@InstallRuntime);
  SendMessage(RuntimeButton.Handle,$160C,0,1);
  FolderLabel := TextAt(92,20);
  Folder := TNewEdit.Create(WizardForm);
  Folder.Parent := Surface;
  Folder.SetBounds(X,ScaleY(115),W-ScaleX(92),ScaleY(24));
  Folder.Text := WizardForm.DirEdit.Text;
  Folder.OnChange := @FolderChanged;
  Browse := ActionAt(X+W-ScaleX(84),113,ScaleX(84),25,@BrowseFolder);
  Desktop := TNewCheckBox.Create(WizardForm);
  Desktop.Parent := Surface;
  Desktop.SetBounds(X,ScaleY(151),W,ScaleY(22));
  Desktop.Checked := FileExists(ExpandConstant('{autodesktop}\SnipLite.lnk'));
  Startup := TNewCheckBox.Create(WizardForm);
  Startup.Parent := Surface;
  Startup.SetBounds(X,ScaleY(180),W,ScaleY(22));
  { The app constant is unavailable until Setup has committed the directory. }
  Startup.Checked := AdminStartup or OwnsRunEntry(Folder.Text);
  if Startup.Checked then Log('Startup selected by default')
  else Log('Startup unselected by default');

  LicenseLink := TNewLinkLabel.Create(WizardForm);
  LicenseLink.Parent := Surface;
  LicenseLink.AutoSize := False;
  LicenseLink.SetBounds(X, ScaleY(220), W, ScaleY(24));
  LicenseLink.UseVisualStyle := True;
  LicenseLink.OnLinkClick := @ViewLicense;

  LogLink := TNewLinkLabel.Create(WizardForm);
  LogLink.Parent := Surface;
  LogLink.AutoSize := False;
  LogLink.SetBounds(X, ScaleY(252), W, ScaleY(24));
  LogLink.UseVisualStyle := True;
  LogLink.Visible := ExpandConstant('{log}') <> '';
  LogLink.OnLinkClick := @LocateLog;
#ifdef InstallerTest
  if not LogLink.Visible or (LogLink.Top + LogLink.Height > Surface.Height) then
    RaiseException('Setup log link is missing or clipped');
#endif
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpWelcome) and (Patch >= 0);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = DownloadProgress.ID then exit;
  ScreenID := CurPageID;
  RenderScreen;
  if CurPageID = wpSelectDir then WizardForm.BackButton.Visible := False;
  if CurPageID = wpInstalling then begin
    WizardForm.PageNameLabel.Caption := L('正在安装 SnipLite','Installing SnipLite');
    WizardForm.PageDescriptionLabel.Caption := L('正在复制程序文件…','Copying program files…');
  end;
  if CurPageID = wpFinished then begin
    WizardForm.FinishedHeadingLabel.Caption := L('SnipLite 安装完成','SnipLite installed');
    WizardForm.FinishedLabel.Caption := L('点击“完成”退出安装程序。','Select Finish to exit setup.');
    WizardForm.NextButton.Caption := L('完成','Finish');
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var Path: String;
begin
  Result := not Busy and not RestartPending;
  if CurPageID = wpWelcome then Result := Result and (Patch >= 0);
  if (CurPageID <> wpSelectDir) or WizardSilent then exit;
  Path := RemoveBackslashUnlessRoot(Trim(Folder.Text));
  if (Path = '') or (Length(Path) <= 3) or FileExists(Path) then begin
    MsgBox(L('请选择有效的安装文件夹。','Choose a valid installation folder.'), mbError, MB_OK);
    Result := False;
    exit;
  end;
#ifndef InstallerTest
  if CheckForMutexes('Global\SnipLite.SingleInstance') then begin
    MsgBox(L('请先从托盘退出 SnipLite，然后再次点击“安装”。','Quit SnipLite from the system tray, then select Install again.'), mbInformation, MB_OK);
    Result := False;
    exit;
  end;
#endif
  if DirExists(Path) and not FileExists(AddBackslash(Path) + 'SnipLite.exe') then
    Result := MsgBox(L('此文件夹已存在。是否将 SnipLite 安装到这里？',
      'This folder already exists. Install SnipLite here?') + #13#10 + Path, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if Busy then begin
    Cancel := False;
    Confirm := False;
    if Downloading then CancelDownload := True;
  end else if (CurPageID = wpWelcome) or (CurPageID = wpSelectDir) then Confirm := False;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if RestartPending or (InstalledPatch < 0) then
    Result := L('请先安装 .NET 10 桌面运行时。','Install .NET 10 Desktop Runtime first.');
#ifndef InstallerTest
  if CheckForMutexes('Global\SnipLite.SingleInstance') then
    Result := L('请从托盘退出正在运行的 SnipLite，再重试安装。','Quit SnipLite from the system tray and retry.');
#endif
  if Result <> '' then Log('Installation blocked: ' + Result);
end;
