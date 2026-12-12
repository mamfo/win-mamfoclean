; ==========================================================================
;  mamfo Clean — instalador (Inno Setup 6)
;  Compilar:  ISCC.exe /DMyAppVersion=1.2.3 installer\setup.iss
; ==========================================================================

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\publish"
#endif

#define MyAppName "mamfo Clean"
#define MyAppPublisher "mamfo.net Software"
#define MyAppURL "https://mamfo.net"
#define MyAppRepo "https://github.com/mamfo/win-mamfoclean"
#define MyAppExeName "MamfoClean.exe"

[Setup]
AppId={{7C2E9A5B-4D1F-4E8A-9C3B-5A2F0D1E8B44}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppRepo}/issues
AppUpdatesURL={#MyAppRepo}/releases
VersionInfoVersion={#MyAppVersion}
VersionInfoProductTextVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoDescription=Limpeza de temporarios dos browsers e do Windows

DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible

OutputDir=Output
OutputBaseFilename=MamfoClean-Setup-{#MyAppVersion}
SetupIconFile=..\src\MamfoClean\Assets\mamfo.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}

Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ChangesAssociations=no
DisableReadyMemo=no
LZMANumBlockThreads=4

[Tasks]
Name: "desktopicon"; Description: "Criar atalho no Ambiente de trabalho"; GroupDescription: "Atalhos:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
; Abre a aplicacao no fim da instalacao — tambem corre em modo silencioso,
; o que permite ao atualizador reiniciar a aplicacao depois da atualizacao.
Filename: "{app}\{#MyAppExeName}"; Description: "Abrir o {#MyAppName}"; Flags: nowait postinstall shellexec

[UninstallDelete]
Type: filesandordirs; Name: "{app}\uninstall"

[Messages]
FinishedLabel=O [name] foi instalado com sucesso. Clique em Concluir para abrir a aplicacao.

; ==========================================================================
;  Runtime do .NET Desktop — instalado automaticamente se faltar
; ==========================================================================
[Code]

function IsDotNetDesktopRuntimeInstalled(): Boolean;
var
  FindRec: TFindRec;
  Dir: String;
  Found: Boolean;
begin
  Found := False;
  Dir := ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App');
  if DirExists(Dir) and FindFirst(Dir + '\*', FindRec) then
  begin
    try
      repeat
        if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
           (Copy(FindRec.Name, 1, 3) = '10.') then
          Found := True;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
  Result := Found;
end;

const
  DotNetUrl = 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe';
  DotNetFileName = 'dotnet-desktop-runtime-win-x64.exe';

{ Devolve '' em caso de sucesso, ou uma mensagem de erro. }
function DownloadDotNetRuntime(): String;
var
  DestFile: String;
  ResultCode: Integer;
begin
  Result := '';
  DestFile := ExpandConstant('{tmp}\' + DotNetFileName);

  WizardForm.StatusLabel.Caption := 'A descarregar o runtime do .NET (uma unica vez)...';
  try
    { BaseName e guardado em TempInstallDir; hash vazio = sem verificacao }
    DownloadTemporaryFile(DotNetUrl, DotNetFileName, '', nil);
  except
    Result := 'Nao foi possivel descarregar o runtime do .NET.'#13#10#13#10 +
              'Instale-o manualmente:'#13#10 +
              'https://dotnet.microsoft.com/download/dotnet/10.0';
    Exit;
  end;

  if not FileExists(DestFile) then
  begin
    Result := 'O runtime do .NET nao foi descarregado.';
    Exit;
  end;

  WizardForm.StatusLabel.Caption := 'A instalar o runtime do .NET...';
  if Exec(DestFile, '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    if not ((ResultCode = 0) or (ResultCode = 3010)) then
      Result := 'Falha ao instalar o runtime do .NET (codigo ' + IntToStr(ResultCode) + ').';
  end
  else
    Result := 'Falha ao lanzar o instalador do runtime do .NET.';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not IsDotNetDesktopRuntimeInstalled() then
    Result := DownloadDotNetRuntime();
end;
