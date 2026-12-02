#define MyAppName "Claude Usage Widget"
#define MyExe "ClaudeUsageWidget.exe"
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

[Setup]
AppId={{B3F2D1C4-6E8A-4B7A-9C55-2D3B9A1F7E10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=system32developer
DefaultDirName={autopf}\{#MyAppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
WizardStyle=modern
ShowLanguageDialog=yes
LanguageDetectionMethod=none
SetupIconFile=..\src\ClaudeUsageWidget\Assets\app.ico
UninstallDisplayIcon={app}\{#MyExe}
OutputDir=..\dist
OutputBaseFilename=ClaudeUsageWidget-Setup
Compression=lzma2/max
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
#if FileExists(SourcePath + "languages\ChineseSimplified.isl")
Name: "chinesesimplified"; MessagesFile: "languages\ChineseSimplified.isl"
#endif
#if FileExists(SourcePath + "languages\Hindi.islu")
Name: "hindi"; MessagesFile: "languages\Hindi.islu"
#endif

[CustomMessages]
english.ClaudePageTitle=Claude folder
english.ClaudePageDesc=Setup could not find your Claude Code configuration.
english.ClaudePageLabel=Select the folder that contains .credentials.json (usually C:\Users\you\.claude). You can skip this and set it later in Settings.
spanish.ClaudePageTitle=Carpeta de Claude
spanish.ClaudePageDesc=No se encontró la configuración de Claude Code.
spanish.ClaudePageLabel=Elige la carpeta que contiene .credentials.json (normalmente C:\Users\tu\.claude). Puedes omitirlo y configurarlo después en Ajustes.

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyExe}"

[Run]
Filename: "{app}\{#MyExe}"; Parameters: "{code:AppArgs}"; Flags: nowait postinstall; Description: "{#MyAppName}"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  DetectedClaude: String;
  ClaudePage: TInputDirWizardPage;

function SettingsExist: Boolean;
begin
  Result := FileExists(ExpandConstant('{userappdata}\ClaudeUsageWidget\settings.json'));
end;

// Looks where Claude Code keeps its configuration: CLAUDE_CONFIG_DIR, then the user profile.
function FindClaude: String;
var
  Dir: String;
begin
  Result := '';
  Dir := GetEnv('CLAUDE_CONFIG_DIR');
  if (Dir <> '') and FileExists(Dir + '\.credentials.json') then
  begin
    Result := Dir;
    Exit;
  end;
  Dir := ExpandConstant('{%USERPROFILE}') + '\.claude';
  if FileExists(Dir + '\.credentials.json') then Result := Dir;
end;

procedure InitializeWizard;
begin
  if SettingsExist then Exit;
  DetectedClaude := FindClaude;
  if DetectedClaude = '' then
  begin
    ClaudePage := CreateInputDirPage(wpWelcome, CustomMessage('ClaudePageTitle'), CustomMessage('ClaudePageDesc'),
      CustomMessage('ClaudePageLabel'), False, '');
    ClaudePage.Add('');
  end;
end;

// First install only: hand the wizard's choices to the app. Updates keep the user's settings untouched.
function AppArgs(Param: String): String;
var
  Code, Folder: String;
begin
  Result := '';
  if SettingsExist then Exit;
  Code := 'en';
  if ActiveLanguage = 'spanish' then Code := 'es'
  else if ActiveLanguage = 'arabic' then Code := 'ar'
  else if ActiveLanguage = 'brazilianportuguese' then Code := 'pt'
  else if ActiveLanguage = 'french' then Code := 'fr'
  else if ActiveLanguage = 'russian' then Code := 'ru'
  else if ActiveLanguage = 'german' then Code := 'de'
  else if ActiveLanguage = 'japanese' then Code := 'ja'
  else if ActiveLanguage = 'chinesesimplified' then Code := 'zh'
  else if ActiveLanguage = 'hindi' then Code := 'hi';
  Result := '--lang=' + Code;
  Folder := DetectedClaude;
  if (Folder = '') and (ClaudePage <> nil) then Folder := ClaudePage.Values[0];
  if Folder <> '' then Result := Result + ' "--claude-folder=' + Folder + '"';
end;

procedure StopApp;
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM {#MyExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopApp;
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopApp;
    RegDeleteValue(HKEY_CURRENT_USER, RunKey, 'ClaudeUsageWidget');
  end;
end;
