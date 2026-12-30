; El instalador de Aureola. Lo llama build.ps1: ISCC /DVersion=1.5.0 /DOrigen=...\release\Aureola /DSalida=...\release aureola.iss
; Se instala solo para quien lo abre, sin pedir administrador. Los ajustes, las listas y las sesiones viven en la carpeta "datos" y no se tocan al actualizar.
#ifndef Version
  #define Version "0.0.0"
#endif
#define Numero Copy(Version, 1, Pos("-", Version + "-") - 1)

[Setup]
AppId={{6E0B7B0C-6C3F-4C1E-9D55-7A1E0C5A9B21}
AppName=Aureola
AppVersion={#Version}
AppVerName=Aureola {#Version}
AppPublisher=Aureola
AppPublisherURL=https://github.com/ezchr/Aureola
AppSupportURL=https://github.com/ezchr/Aureola/issues
VersionInfoVersion={#Numero}
VersionInfoDescription=Aureola
DefaultDirName={localappdata}\Programs\Aureola
DisableProgramGroupPage=yes
DisableDirPage=no
DisableWelcomePage=no
UsePreviousAppDir=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#Salida}
OutputBaseFilename=Aureola-{#Version}-instalador
SetupIconFile=..\aureola.ico
UninstallDisplayIcon={app}\app\Aureola.exe
UninstallDisplayName=Aureola
WizardStyle=modern dark
WizardImageFile=lado.bmp
WizardSmallImageFile=logo.bmp
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
CloseApplications=no

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
es.WelcomeLabel1=Aureola
en.WelcomeLabel1=Aureola
es.WelcomeLabel2=Luces que siguen tu música, la letra en grande, karaoke y más.%n%nSe instala solo para ti y no pide permisos de administrador. Es gratis y de código abierto.
en.WelcomeLabel2=Lights that follow your music, big lyrics, karaoke and more.%n%nIt installs just for you and doesn't ask for administrator rights. It's free and open source.

[CustomMessages]
es.Escritorio=Poner un acceso directo en el escritorio
en.Escritorio=Add a desktop shortcut
es.Arranque=Abrir Aureola al iniciar Windows
en.Arranque=Open Aureola when Windows starts
es.Abrir=Abrir Aureola
en.Abrir=Open Aureola
es.Cerrando=Cerrando Aureola...
en.Cerrando=Closing Aureola...
es.NoCierra=Aureola sigue abierta. Ciérrala desde su icono, junto al reloj, y vuelve a intentarlo.
en.NoCierra=Aureola is still open. Exit it from its icon, next to the clock, and try again.
es.Borrar=¿Borrar también tus ajustes, tus listas y las sesiones iniciadas?%n%nSi piensas volver a instalar Aureola, elige No.
en.Borrar=Also delete your settings, playlists and sign-ins?%n%nIf you plan to install Aureola again, choose No.

[Tasks]
Name: "escritorio"; Description: "{cm:Escritorio}"
Name: "arranque"; Description: "{cm:Arranque}"; Flags: unchecked

[InstallDelete]
; lo de la version anterior: los datos no estan ahi
Type: filesandordirs; Name: "{app}\app"

[Files]
Source: "{#Origen}\app\*"; DestDir: "{app}\app"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "{#Origen}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Origen}\THIRD_PARTY.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Aureola"; Filename: "{app}\app\Aureola.exe"; IconFilename: "{app}\app\Aureola.exe"
Name: "{autodesktop}\Aureola"; Filename: "{app}\app\Aureola.exe"; Tasks: escritorio

[Registry]
; la misma clave que usa la app en Ajustes, Sistema
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Aureola"; ValueData: """{app}\app\Aureola.exe"""; Tasks: arranque; Check: PrimeraVez

[Run]
Filename: "{app}\app\Aureola.exe"; Description: "{cm:Abrir}"; Flags: postinstall nowait skipifsilent
Filename: "{app}\app\Aureola.exe"; Parameters: "--espera"; Flags: nowait; Check: PideAbrir

[UninstallDelete]
Type: filesandordirs; Name: "{app}\app"
Type: dirifempty; Name: "{app}"

[Code]
function OpenEventW(Acceso: DWORD; Hereda: BOOL; Nombre: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Asa: THandle): BOOL; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Asa: THandle): BOOL; external 'CloseHandle@kernel32.dll stdcall';
var Habia: Boolean;

{ Aureola sabe cerrarse sola: guarda todo y devuelve los volumenes a su sitio }
function Cerrar(): Boolean;
var A: THandle; I: Integer;
begin
  if CheckForMutexes('Aureola.unica') then begin
    A := OpenEventW($0002, False, 'Aureola.salir');
    if A <> 0 then begin SetEvent(A); CloseHandle(A); end;
    for I := 1 to 60 do begin if not CheckForMutexes('Aureola.unica') then break; Sleep(250); end;
    Sleep(400);
  end;
  Result := not CheckForMutexes('Aureola.unica');
end;

function InitializeSetup(): Boolean; begin Habia := RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E0B7B0C-6C3F-4C1E-9D55-7A1E0C5A9B21}_is1'); Result := True; end;
function PrimeraVez(): Boolean; begin Result := not Habia; end;
function PideAbrir(): Boolean; var I: Integer; begin Result := False; for I := 1 to ParamCount do if CompareText(ParamStr(I), '/ABRIR') = 0 then Result := WizardSilent; end;
function PrepareToInstall(var NeedsRestart: Boolean): String; begin Result := ''; if not Cerrar() then Result := CustomMessage('NoCierra'); end;
function InitializeUninstall(): Boolean; begin Result := Cerrar(); if not Result then MsgBox(CustomMessage('NoCierra'), mbInformation, MB_OK); end;

procedure CurUninstallStepChanged(Paso: TUninstallStep);
var V: String;
begin
  if Paso = usPostUninstall then begin
    { el arranque con Windows, solo si es el de esta carpeta }
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Aureola', V) and (Pos(LowerCase(ExpandConstant('{app}')), LowerCase(V)) > 0) then RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Aureola');
    if DirExists(ExpandConstant('{app}\datos')) and not UninstallSilent then
      if MsgBox(CustomMessage('Borrar'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then begin DelTree(ExpandConstant('{app}\datos'), True, True, True); RemoveDir(ExpandConstant('{app}')); end;
  end;
end;
