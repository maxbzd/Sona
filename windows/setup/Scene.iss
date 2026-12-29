; Keep errors, conflicts, and restart choices under Inno Setup control.
[Code]
function OpenScene(Parent, Next, Cancel: HWND; Russian, Updating, Shortcut: Integer; VersionLabel: String): Integer;
  external 'OpenScene@files:SonaScene.dll stdcall delayload';
function PageScene(Page: Integer): Integer;
  external 'PageScene@files:SonaScene.dll stdcall delayload';
function AdvanceScene(Value: Integer): Integer;
  external 'AdvanceScene@files:SonaScene.dll stdcall delayload';
function ReadScene: Integer;
  external 'ReadScene@files:SonaScene.dll stdcall delayload';
function EndScene: Integer;
  external 'EndScene@files:SonaScene.dll stdcall delayload';

var
  Visual, Loaded, DesktopChoice: Boolean;
  OldWidth, OldHeight: Integer;
  OldBorder: TFormBorderStyle;
  OldColor: TColor;

procedure RestoreWizard;
begin
  if Loaded then begin
    EndScene;
    Loaded := False;
  end;
  Visual := False;
  WizardForm.BorderStyle := OldBorder;
  WizardForm.ClientWidth := OldWidth;
  WizardForm.ClientHeight := OldHeight;
  WizardForm.Color := OldColor;
end;

procedure InitializeWizard;
var
  Prev, ExistingLink: Boolean;
begin
  if WizardSilent then Exit;
  OldBorder := WizardForm.BorderStyle;
  OldWidth := WizardForm.ClientWidth;
  OldHeight := WizardForm.ClientHeight;
  OldColor := WizardForm.Color;
  WizardForm.BorderStyle := bsNone;
  WizardForm.Color := clBlack;
  WizardForm.ClientWidth := ScaleX(544);
  WizardForm.ClientHeight := ScaleX(454);
  Prev := FileExists(AddBackslash(WizardDirValue) + 'Sona.exe');
  ExistingLink := FileExists(ExpandConstant('{userdesktop}\Sona.lnk'));
  DesktopChoice := WizardIsTaskSelected('desktopicon') and not ExistingLink;
  try
    Visual := OpenScene(WizardForm.Handle, WizardForm.NextButton.Handle, WizardForm.CancelButton.Handle,
      Ord(ActiveLanguage = 'ru'), Ord(Prev), Ord(DesktopChoice) + 2 * Ord(ExistingLink), '{#ShortVersion}') = 1;
    Loaded := True;
  except
    Log('Sona scene unavailable. Using the standard setup wizard.');
  end;
  if not Visual then RestoreWizard;
end;

procedure DeinitializeSetup;
begin
  if Loaded then EndScene;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := Visual and (PageID = wpSelectTasks);
end;

function DesktopSelected: Boolean;
begin
  if Visual then Result := DesktopChoice else Result := WizardIsTaskSelected('desktopicon');
  if FileExists(ExpandConstant('{userdesktop}\Sona.lnk')) then Result := False;
end;

function NextButtonClick(PageID: Integer): Boolean;
begin
  Result := True;
  if not Visual then Exit;
  if PageID = wpWelcome then begin
    DesktopChoice := (ReadScene and 1) <> 0;
    PageScene(1);
  end;
  if (PageID = wpFinished) and (WizardForm.RunList.Items.Count > 0) then
    WizardForm.RunList.Checked[0] := (ReadScene and 2) <> 0;
end;

procedure CurPageChanged(PageID: Integer);
begin
  if not Visual then Exit;
  case PageID of
    wpWelcome: PageScene(0);
    wpInstalling: PageScene(1);
    wpFinished: begin
      if WizardForm.YesRadio.Visible then RestoreWizard else PageScene(2);
    end;
    wpPreparing: PageScene(-2);
    else RestoreWizard;
  end;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
begin
  if Visual and (MaxProgress > 0) then
    AdvanceScene(Round(1000.0 * CurProgress / MaxProgress));
end;

procedure CancelButtonClick(PageID: Integer; var Cancel, Confirm: Boolean);
begin
  if Visual and (PageID = wpWelcome) then Confirm := False;
end;
