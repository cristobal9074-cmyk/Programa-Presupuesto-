; Inno Setup 6.x — Presupuesto Eléctrico PRO
; Genera: PresupuestoElectricoPRO-Setup-3.140.0.exe
;
; ANTES DE COMPILAR:
;   1. Publica la app con:
;      dotnet publish src\PresupuestoElectrico.WinForms\PresupuestoElectrico.WinForms.csproj ^
;             -c Release -r win-x64 --self-contained true ^
;             -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true ^
;             -o publish\win-x64
;   2. Coloca tu ícono en installer\icon.ico
;   3. Abre este .iss con Inno Setup Compiler y haz clic en Compile

#define AppName      "Presupuesto Eléctrico PRO"
#define AppVersion   "3.140.0"
#define AppPublisher "Tu empresa"
#define AppURL       "https://tuempresa.cl"
#define AppExeName   "PresupuestoElectrico.exe"
#define PublishDir   "..\publish\win-x64"

[Setup]
AppId={{A7F3B2C1-D4E5-4F6A-B8C9-0D1E2F3A4B5C}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
AllowNoIcons=no
LicenseFile=
OutputDir=output
OutputBaseFilename=PresupuestoElectricoPRO-Setup-{#AppVersion}
SetupIconFile=icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
WizardSizePercent=120
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
ShowLanguageDialog=no
LanguageDetectionMethod=none

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el &escritorio"; GroupDescription: "Accesos directos:"; Flags: checked

[Files]
Source: "{#PublishDir}\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}";      Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\{#AppExeName}"
Name: "{group}\Desinstalar {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Iniciar {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Limpia preferencias de usuario solo si el usuario lo pide explícitamente,
; por lo que NO borramos %LOCALAPPDATA%\PresupuestoElectricoPRO\ al desinstalar.
