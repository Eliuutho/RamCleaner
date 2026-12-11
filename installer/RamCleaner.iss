; RamCleaner - script de Inno Setup 6
; Compilar con installer\build.ps1: compila los exes en ..\build, lee la version de
; AppInfo.Version (RamCleanerTray.cs) y la pasa aqui con /DMyAppVersion=x.y.z.
; El Setup se llama siempre RamCleaner-Setup.exe (sin version en el nombre) para que el
; enlace de descarga del README y el actualizador integrado apunten siempre al mismo archivo.

#define MyAppName "RamCleaner"
#ifndef MyAppVersion
  #define MyAppVersion "1.1.1"
#endif
#define MyAppPublisher "Eliuutho"
#define MyAppURL "https://github.com/Eliuutho/RamCleaner"
#define MyAppExeName "RamCleanerTray.exe"
#define BuildDir "..\build"

[Setup]
AppId={{8F3C2B5E-7D41-4A9B-B6E2-5C1F0A9D3E47}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
AppCopyright=Copyright (c) 2026 {#MyAppPublisher} - MIT License
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
OutputDir=Output
OutputBaseFilename={#MyAppName}-Setup
SetupIconFile=RamCleaner.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
WizardImageFile=assets\wizard-*.bmp
WizardSmallImageFile=assets\wizard-small-*.bmp
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=auto
SetupLogging=yes
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoDescription={#MyAppName} Setup
VersionInfoCopyright=Copyright (c) 2026 {#MyAppPublisher}

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"; LicenseFile: "EULA.txt"; InfoBeforeFile: "INFO.txt"
Name: "en"; MessagesFile: "compiler:Default.isl"; LicenseFile: "EULA-en.txt"; InfoBeforeFile: "INFO-en.txt"

[CustomMessages]
es.TypeFull=Instalación completa (recomendada)
es.TypeMinimal=Solo RamCleaner (sin CpuWatch)
es.TypeCustom=Instalación personalizada
es.CompTray=RamCleaner (icono de bandeja y limpieza de RAM)
es.CompCpu=CpuWatch (vigilante de picos de CPU)
es.GroupStartup=Inicio automático:
es.TaskAutostart=Iniciar con Windows (tarea programada, sin ventana UAC en cada inicio)
es.CleanNow=Limpiar memoria ahora
es.OpenFolder=Carpeta de RamCleaner (registros y configuración)
es.CommentTray=Icono de bandeja con el %% de RAM. Doble clic = limpiar, clic derecho = opciones.
es.CommentClean=Libera memoria una sola vez en silencio y sale
es.StatusTasks=Registrando tareas programadas...
es.NeedDotNet=RamCleaner necesita .NET Framework 4.5 o superior, incluido en Windows 10 y 11.%n%nActive ".NET Framework" en "Activar o desactivar las características de Windows" y vuelva a ejecutar el instalador.
en.TypeFull=Full installation (recommended)
en.TypeMinimal=RamCleaner only (without CpuWatch)
en.TypeCustom=Custom installation
en.CompTray=RamCleaner (tray icon and RAM cleaner)
en.CompCpu=CpuWatch (CPU spike watcher)
en.GroupStartup=Autostart:
en.TaskAutostart=Start with Windows (scheduled task, no UAC prompt on logon)
en.CleanNow=Clean memory now
en.OpenFolder=RamCleaner folder (logs and settings)
en.CommentTray=Tray icon showing RAM %%. Double-click = clean, right-click = options.
en.CommentClean=Frees memory once, silently, and exits
en.StatusTasks=Registering scheduled tasks...
en.NeedDotNet=RamCleaner requires .NET Framework 4.5 or later, which ships with Windows 10 and 11.%n%nEnable ".NET Framework" under "Turn Windows features on or off" and run the installer again.

[Types]
Name: "full"; Description: "{cm:TypeFull}"
Name: "minimal"; Description: "{cm:TypeMinimal}"
Name: "custom"; Description: "{cm:TypeCustom}"; Flags: iscustom

[Components]
Name: "tray"; Description: "{cm:CompTray}"; Types: full minimal custom; Flags: fixed
Name: "cpuwatch"; Description: "{cm:CompCpu}"; Types: full

[Tasks]
Name: "autostart"; Description: "{cm:TaskAutostart}"; GroupDescription: "{cm:GroupStartup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#BuildDir}\RamCleanerTray.exe"; DestDir: "{app}"; Components: tray; Flags: ignoreversion
Source: "{#BuildDir}\CpuWatch.exe"; DestDir: "{app}"; Components: cpuwatch; Flags: ignoreversion
Source: "tareas.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{cm:CommentTray}"
Name: "{group}\{cm:CleanNow}"; Filename: "{app}\{#MyAppExeName}"; Parameters: "-clean"; Comment: "{cm:CommentClean}"
Name: "{group}\{cm:OpenFolder}"; Filename: "{app}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{cm:CommentTray}"; Tasks: desktopicon

[Run]
; Tareas programadas (solo si el usuario marco "Iniciar con Windows")
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\tareas.ps1"" -Mode install -Dir ""{app}"""; Tasks: autostart; Components: not cpuwatch; Flags: runhidden waituntilterminated; StatusMsg: "{cm:StatusTasks}"
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\tareas.ps1"" -Mode install -Dir ""{app}"" -CpuWatch"; Tasks: autostart; Components: cpuwatch; Flags: runhidden waituntilterminated; StatusMsg: "{cm:StatusTasks}"
; CpuWatch no tiene interfaz: arranca en segundo plano al terminar
Filename: "{app}\CpuWatch.exe"; Components: cpuwatch; Flags: nowait runhidden
; RamCleaner: casilla "Ejecutar" en la ultima pagina (o directo en instalacion silenciosa)
; postinstall corre como el usuario original (sin elevar); el manifest pide admin, asi que
; CreateProcess falla con 740. shellexec usa ShellExecute, que muestra el aviso de UAC.
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent shellexec
Filename: "{app}\{#MyAppExeName}"; Flags: nowait; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#MyAppExeName} /T"; Flags: runhidden; RunOnceId: "KillTray"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM CpuWatch.exe /T"; Flags: runhidden; RunOnceId: "KillCpuWatch"
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\tareas.ps1"" -Mode uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveTasks"

[UninstallDelete]
Type: files; Name: "{app}\RamCleaner.log"
Type: files; Name: "{app}\CpuWatch.log"
Type: files; Name: "{app}\config.ini"
Type: files; Name: "{app}\CpuWatch.ini"
Type: dirifempty; Name: "{app}"

[Code]
function IsDotNet45Installed: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release)
            and (Release >= 378389);
end;

function InitializeSetup: Boolean;
begin
  Result := IsDotNet45Installed;
  if not Result then
    MsgBox(CustomMessage('NeedDotNet'), mbError, MB_OK);
end;

procedure KillProcess(const ExeName: String);
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ' + ExeName + ' /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

// Cierra instancias en ejecucion (de esta u otra carpeta) antes de copiar archivos
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillProcess('{#MyAppExeName}');
  KillProcess('CpuWatch.exe');
  Sleep(500);
  Result := '';
end;
